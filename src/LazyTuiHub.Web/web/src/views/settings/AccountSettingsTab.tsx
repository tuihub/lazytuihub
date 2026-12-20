import {
  ActionButton,
  Badge,
  Button,
  Cell,
  Column,
  Content,
  DialogContainer,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  Row,
  StatusLight,
  TableBody,
  TableHeader,
  TableView,
  Text,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { useHostI18n } from '../../i18n';
import { formatHostError, revokeSession } from '../../services/apiClient';
import {
  configureAccessGrant,
  inspectAccess,
  inspectCluster,
  revokeAccessApiKey,
} from '../../services/controlApi';
import { hostMediaPlayer } from '../../services/mediaPlayer';
import { notifyHost, useShellStore } from '../../state/shellStore';
import type { BootstrapResponse, IssuedApiKeyResponse } from '../../types/api';
import {
  AssignDeviceDialog,
  CreateSpaceDialog,
  CreateUserDialog,
  GrantAccessDialog,
  IssueApiKeyDialog,
} from './AccountSettingsDialogs';

interface AccountSettingsTabProps {
  bootstrap: BootstrapResponse;
}

const sectionCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 20,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const rowBetween = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 16,
  flexWrap: 'wrap',
});

const inlineCluster = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const accountForm = style({
  display: 'flex',
  alignItems: 'end',
  gap: 12,
  flexWrap: 'wrap',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const monoText = style({
  font: 'code-xs',
  color: 'body',
});

const tokenPreview = style({
  padding: 12,
  borderRadius: 'default',
  backgroundColor: 'layer-1',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  font: 'code-xs',
  wordBreak: 'break-all',
  marginTop: 8,
});

const centerRow = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
  paddingY: 8,
});

function formatTimestamp(iso: string, locale: string): string {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(parsed);
}

export function AccountSettingsTab({ bootstrap }: AccountSettingsTabProps) {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();
  const authToken = useShellStore((state) => state.authToken);
  const selectedSpace = useShellStore((state) => state.selectedSpace);
  const setSelectedSpace = useShellStore((state) => state.setSelectedSpace);
  const clearSession = useShellStore((state) => state.clearSession);

  const [spaceDraft, setSpaceDraft] = useState<string>(selectedSpace ?? '');
  const [signingOut, setSigningOut] = useState(false);
  const [newlyIssuedKey, setNewlyIssuedKey] = useState<IssuedApiKeyResponse | null>(null);
  const [activeDialog, setActiveDialog] = useState<
    'create-space' | 'create-user' | 'assign-device' | 'grant' | 'issue-key' | null
  >(null);

  useEffect(() => {
    setSpaceDraft(selectedSpace ?? '');
  }, [selectedSpace]);

  const accessQuery = useQuery({
    queryKey: ['host-access', authToken ?? 'local', selectedSpace ?? 'default'],
    queryFn: inspectAccess,
    enabled: bootstrap.accessEnabled,
    retry: false,
  });

  const clusterQuery = useQuery({
    queryKey: ['host-cluster-device-suggestions'],
    queryFn: inspectCluster,
    enabled:
      bootstrap.accessEnabled &&
      Boolean(accessQuery.data?.canManageDevices) &&
      bootstrap.session.canManageOperations,
    retry: false,
  });

  const refreshAccessQueries = () => {
    void queryClient.invalidateQueries({ queryKey: ['host-access'] });
    void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
  };

  const switchToSpace = (spaceId: string | null) => {
    setSpaceDraft(spaceId ?? '');
    setSelectedSpace(spaceId);
    hostMediaPlayer.clear();
    void queryClient.invalidateQueries();
    notifyHost({
      tone: 'info',
      title: t('settings.account.accountUpdatedTitle'),
      description: spaceId
        ? t('settings.account.accountUpdatedOverride', { account: spaceId })
        : t('settings.account.accountUpdatedPersonal'),
    });
  };

  const revokeMutation = useMutation({
    mutationFn: (grant: { username: string; uri: string; subjectKind: 'principal' | 'group' }) =>
      configureAccessGrant(grant.username, grant.uri, 'none', { subjectKind: grant.subjectKind }),
    onSuccess: (updated) => {
      notifyHost({
        tone: 'info',
        title: t('settings.access.revokeSuccess', { username: updated.username }),
        description: updated.uri,
      });
      refreshAccessQueries();
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('common.requestFailed'),
        description: formatHostError(error, t, t('common.requestFailed'), locale),
      });
    },
  });

  const revokeApiKeyMutation = useMutation({
    mutationFn: (keyId: string) => revokeAccessApiKey(keyId),
    onSuccess: () => {
      notifyHost({
        tone: 'info',
        title: t('settings.apiKeys.revokedSuccess'),
      });
      refreshAccessQueries();
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('common.requestFailed'),
        description: formatHostError(error, t, t('common.requestFailed'), locale),
      });
    },
  });

  const handleSwitchSpace = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    switchToSpace(spaceDraft.trim() || null);
  };

  const handleSignOut = async () => {
    setSigningOut(true);
    try {
      await revokeSession();
    } catch (error) {
      notifyHost({
        tone: 'notice',
        title: t('settings.account.revokeNoticeTitle'),
        description: formatHostError(error, t, t('settings.account.revokeNoticeFallback'), locale),
      });
    } finally {
      clearSession('signed_out');
      queryClient.clear();
      setSigningOut(false);
    }
  };

  const suggestedDevices = useMemo(() => {
    const names = new Set<string>();
    if (bootstrap.cluster.id) {
      names.add(bootstrap.cluster.id);
    }
    for (const peer of clusterQuery.data?.peers ?? []) {
      if (peer.id) {
        names.add(peer.id);
      }
    }
    return Array.from(names).sort();
  }, [bootstrap.cluster.id, clusterQuery.data?.peers]);

  const session = bootstrap.session;
  const access = accessQuery.data;
  const accessibleSpaces = bootstrap.accessibleSpaces;

  return (
    <>
      <section className={sectionCard}>
        <div className={rowBetween}>
          <div>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {session.displayName || session.username}
              </Heading>
              <Badge variant="informative" fillStyle="subtle">
                {t('settings.account.accountBadge', { account: session.space })}
              </Badge>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.account.authProviderBadge', {
                  provider: session.authProviderId || bootstrap.authDescriptor.providerId,
                })}
              </Badge>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.account.permissionProviderBadge', {
                  provider: bootstrap.permissionProviderId,
                })}
              </Badge>
              {session.maxMode && session.maxMode !== 'all' ? (
                <Badge variant="notice" fillStyle="subtle">
                  {t('settings.account.maxModeBadge', { mode: session.maxMode })}
                </Badge>
              ) : null}
              {session.managesSpace ? (
                <Badge variant="positive" fillStyle="subtle">
                  {t('settings.account.ownerBadge')}
                </Badge>
              ) : null}
              {session.canManageOperations ? (
                <Badge variant="neutral" fillStyle="subtle">
                  {t('settings.account.operationsWriteBadge')}
                </Badge>
              ) : null}
            </div>
            <Text styles={mutedText}>
              {bootstrap.accessEnabled
                ? session.expireTime
                  ? t('settings.account.sessionExpires', {
                      time: formatTimestamp(session.expireTime, locale),
                    })
                  : t('settings.account.authenticatedSession')
                : t('settings.account.localMode')}
            </Text>
          </div>

          {bootstrap.accessEnabled && authToken ? (
            <Button
              variant="negative"
              isPending={signingOut}
              isDisabled={signingOut}
              onPress={() => void handleSignOut()}
            >
              {t('auth.signOutButton')}
            </Button>
          ) : null}
        </div>

        {bootstrap.accessEnabled ? (
          <>
            <Divider />
            <form onSubmit={handleSwitchSpace} className={accountForm}>
              <TextField
                label={t('settings.account.overrideLabel')}
                value={spaceDraft}
                onChange={setSpaceDraft}
                placeholder={t('settings.account.overridePlaceholder')}
                styles={style({ minWidth: '[280px]', flexGrow: 1 })}
              />
              <Button type="submit" variant="secondary">
                {t('settings.account.switchAccount')}
              </Button>
              {selectedSpace ? (
                <Button variant="secondary" fillStyle="outline" onPress={() => switchToSpace(null)}>
                  {t('shell.usePersonalAccount')}
                </Button>
              ) : null}
            </form>
          </>
        ) : null}
      </section>

      <section className={sectionCard}>
        <div className={rowBetween}>
          <div className={inlineCluster}>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
              {t('settings.spaces.title')}
            </Heading>
            <Badge variant="neutral" fillStyle="subtle">
              {t('settings.spaces.count', { count: accessibleSpaces.length })}
            </Badge>
          </div>
          {session.canCreateSpaces ? (
            <Button variant="accent" onPress={() => setActiveDialog('create-space')}>
              {t('settings.spaces.createButton')}
            </Button>
          ) : null}
        </div>
        <Text styles={mutedText}>{t('settings.spaces.subtitle')}</Text>

        {accessibleSpaces.length > 0 ? (
          <TableView aria-label={t('settings.spaces.tableAria')} styles={style({ width: 'full' })}>
            <TableHeader>
              <Column id="name" isRowHeader>
                {t('settings.spaces.colName')}
              </Column>
              <Column id="id">{t('settings.spaces.colId')}</Column>
              <Column id="role">{t('settings.spaces.colRole')}</Column>
              <Column id="action">{t('settings.access.colAction')}</Column>
            </TableHeader>
            <TableBody items={accessibleSpaces}>
              {(space) => {
                const isCurrent = space.spaceId === session.space;
                return (
                  <Row id={space.spaceId} textValue={`${space.displayName} ${space.spaceId}`}>
                    <Cell>
                      <div className={inlineCluster}>
                        <span>{space.displayName}</span>
                        {isCurrent ? (
                          <Badge size="S" variant="positive" fillStyle="subtle">
                            {t('settings.spaces.activeBadge')}
                          </Badge>
                        ) : null}
                        {space.shared ? (
                          <Badge size="S" variant="informative" fillStyle="subtle">
                            {t('settings.spaces.sharedBadge')}
                          </Badge>
                        ) : null}
                      </div>
                    </Cell>
                    <Cell>
                      <span className={monoText}>{space.spaceId}</span>
                    </Cell>
                    <Cell>
                      {space.canManage
                        ? t('settings.spaces.roleManager')
                        : t('settings.spaces.roleMember')}
                    </Cell>
                    <Cell>
                      <ActionButton
                        size="S"
                        isQuiet
                        isDisabled={isCurrent}
                        onPress={() => switchToSpace(space.defaultSpace ? null : space.spaceId)}
                      >
                        {isCurrent ? t('settings.spaces.activeBadge') : t('settings.spaces.switch')}
                      </ActionButton>
                    </Cell>
                  </Row>
                );
              }}
            </TableBody>
          </TableView>
        ) : null}
      </section>

      {bootstrap.accessEnabled && accessQuery.isLoading ? (
        <section className={sectionCard}>
          <div className={centerRow}>
            <ProgressCircle
              size="S"
              aria-label={t('settings.access.loadingAria')}
              isIndeterminate
            />
            <Text>{t('settings.access.loadingText')}</Text>
          </div>
        </section>
      ) : null}

      {bootstrap.accessEnabled && accessQuery.isError ? (
        <InlineAlert variant="negative">
          <Heading>{t('settings.access.loadFailedHeading')}</Heading>
          <Content>
            {formatHostError(accessQuery.error, t, t('common.requestFailed'), locale)}
          </Content>
        </InlineAlert>
      ) : null}

      {access?.supportsApiKeys ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.apiKeys.title')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.apiKeys.count', { count: access.apiKeys.length })}
              </Badge>
            </div>
            <Button variant="secondary" onPress={() => setActiveDialog('issue-key')}>
              {t('settings.apiKeys.issueButton')}
            </Button>
          </div>

          {newlyIssuedKey ? (
            <InlineAlert variant="informative">
              <Heading>{t('settings.apiKeys.copyHeading')}</Heading>
              <Content>
                <div>{t('settings.apiKeys.copyBody')}</div>
                <div className={tokenPreview}>{newlyIssuedKey.token}</div>
              </Content>
            </InlineAlert>
          ) : null}

          {access.apiKeys.length === 0 ? (
            <Text styles={mutedText}>{t('settings.apiKeys.empty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.apiKeys.tableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="name" isRowHeader>
                  {t('settings.apiKeys.colName')}
                </Column>
                <Column id="principal">{t('settings.access.colUsername')}</Column>
                <Column id="maxMode">{t('settings.apiKeys.colMaxMode')}</Column>
                <Column id="scope">{t('settings.apiKeys.colScope')}</Column>
                <Column id="action">{t('settings.access.colAction')}</Column>
              </TableHeader>
              <TableBody items={access.apiKeys}>
                {(apiKey) => (
                  <Row id={apiKey.keyId} textValue={`${apiKey.displayName} ${apiKey.principal}`}>
                    <Cell>{apiKey.displayName}</Cell>
                    <Cell>{apiKey.principal}</Cell>
                    <Cell>
                      <Badge size="S" variant="neutral" fillStyle="subtle">
                        {apiKey.maxMode}
                      </Badge>
                    </Cell>
                    <Cell>
                      <span className={monoText}>
                        {apiKey.scopedSpace || t('settings.apiKeys.allSpaces')}
                      </span>
                    </Cell>
                    <Cell>
                      <ActionButton
                        size="S"
                        isQuiet
                        isDisabled={revokeApiKeyMutation.isPending}
                        onPress={() => revokeApiKeyMutation.mutate(apiKey.keyId)}
                      >
                        {t('common.revoke')}
                      </ActionButton>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      {access?.supportsDirectGrants &&
      (access.canManageSpaceGrants || access.ownedDevices.length > 0) ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.issuedTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.grants.count', { count: access.issuedGrants.length })}
              </Badge>
            </div>
            <Button variant="accent" onPress={() => setActiveDialog('grant')}>
              {t('settings.access.grantButton')}
            </Button>
          </div>

          {access.issuedGrants.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.issuedEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.issuedTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="username" isRowHeader>
                  {t('settings.access.colUsername')}
                </Column>
                <Column id="uri">{t('settings.grants.colUri')}</Column>
                <Column id="effect">{t('settings.access.colEffect')}</Column>
                <Column id="read">{t('settings.grants.colRead')}</Column>
                <Column id="write">{t('settings.grants.colWrite')}</Column>
                <Column id="action">{t('settings.access.colAction')}</Column>
              </TableHeader>
              <TableBody items={access.issuedGrants}>
                {(grant) => (
                  <Row
                    id={`${grant.subjectKind}:${grant.username}:${grant.uri}:${grant.denied ? 'deny' : 'allow'}`}
                    textValue={`${grant.username} ${grant.uri}`}
                  >
                    <Cell>
                      <div className={inlineCluster}>
                        <span>{grant.username}</span>
                        {grant.subjectKind === 'group' ? (
                          <Badge size="S" variant="informative" fillStyle="subtle">
                            {t('settings.access.subjectKindGroup')}
                          </Badge>
                        ) : null}
                      </div>
                    </Cell>
                    <Cell>
                      <span className={monoText}>{grant.uri}</span>
                    </Cell>
                    <Cell>
                      <Badge
                        size="S"
                        variant={grant.denied ? 'negative' : 'positive'}
                        fillStyle="subtle"
                      >
                        {grant.denied
                          ? t('settings.access.grantEffectDeny')
                          : t('settings.access.grantEffectAllow')}
                      </Badge>
                    </Cell>
                    <Cell>
                      <StatusLight
                        size="S"
                        variant={
                          grant.canRead ? (grant.denied ? 'negative' : 'positive') : 'neutral'
                        }
                      >
                        {grant.canRead ? t('common.allowed') : t('common.denied')}
                      </StatusLight>
                    </Cell>
                    <Cell>
                      <StatusLight
                        size="S"
                        variant={
                          grant.canWrite ? (grant.denied ? 'negative' : 'positive') : 'neutral'
                        }
                      >
                        {grant.canWrite ? t('common.allowed') : t('common.denied')}
                      </StatusLight>
                    </Cell>
                    <Cell>
                      <ActionButton
                        size="S"
                        isQuiet
                        isDisabled={revokeMutation.isPending}
                        onPress={() =>
                          revokeMutation.mutate({
                            username: grant.username,
                            uri: grant.uri,
                            subjectKind: grant.subjectKind,
                          })
                        }
                      >
                        {t('common.revoke')}
                      </ActionButton>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      {access?.canManageUsers ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.usersTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.access.usersCount', { count: access.users.length })}
              </Badge>
            </div>
            {access.supportsPasswordUsers ? (
              <Button variant="secondary" onPress={() => setActiveDialog('create-user')}>
                {t('settings.access.createUserButton')}
              </Button>
            ) : null}
          </div>

          {access.users.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.usersEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.usersTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="username" isRowHeader>
                  {t('settings.access.colUsername')}
                </Column>
                <Column id="account">{t('settings.access.colAccount')}</Column>
              </TableHeader>
              <TableBody items={access.users}>
                {(user) => (
                  <Row id={user.userId} textValue={user.username}>
                    <Cell>{user.username}</Cell>
                    <Cell>
                      <span className={monoText}>{user.defaultSpace}</span>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      {access?.canManageDevices ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.devicesTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.access.devicesCount', { count: access.devices.length })}
              </Badge>
            </div>
            <Button variant="secondary" onPress={() => setActiveDialog('assign-device')}>
              {t('settings.access.assignDeviceButton')}
            </Button>
          </div>

          {access.devices.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.devicesEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.devicesTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="device" isRowHeader>
                  {t('settings.access.colDevice')}
                </Column>
                <Column id="owner">{t('settings.access.colOwner')}</Column>
                <Column id="account">{t('settings.access.colAccount')}</Column>
              </TableHeader>
              <TableBody items={access.devices}>
                {(dev) => (
                  <Row id={dev.device} textValue={`${dev.device} ${dev.ownerUsername}`}>
                    <Cell>
                      <span className={monoText}>{dev.device}</span>
                    </Cell>
                    <Cell>{dev.ownerUsername}</Cell>
                    <Cell>
                      <span className={monoText}>{dev.ownerSpace}</span>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      <section className={sectionCard}>
        <div className={rowBetween}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            {t('settings.grants.title')}
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {t('settings.grants.count', { count: session.grants.length })}
          </Badge>
        </div>

        {session.grants.length === 0 ? (
          <InlineAlert variant="informative">
            <Heading>{t('settings.grants.emptyHeading')}</Heading>
            <Content>
              {session.managesSpace
                ? t('settings.grants.emptyOwner')
                : t('settings.grants.emptyOther')}
            </Content>
          </InlineAlert>
        ) : (
          <TableView aria-label={t('settings.grants.tableAria')} styles={style({ width: 'full' })}>
            <TableHeader>
              <Column id="uri" isRowHeader>
                {t('settings.grants.colUri')}
              </Column>
              <Column id="effect">{t('settings.access.colEffect')}</Column>
              <Column id="read">{t('settings.grants.colRead')}</Column>
              <Column id="write">{t('settings.grants.colWrite')}</Column>
            </TableHeader>
            <TableBody items={session.grants}>
              {(grant) => (
                <Row id={`${grant.uri}:${grant.denied ? 'deny' : 'allow'}`} textValue={grant.uri}>
                  <Cell>
                    <span className={monoText}>{grant.uri}</span>
                  </Cell>
                  <Cell>
                    <Badge
                      size="S"
                      variant={grant.denied ? 'negative' : 'positive'}
                      fillStyle="subtle"
                    >
                      {grant.denied
                        ? t('settings.access.grantEffectDeny')
                        : t('settings.access.grantEffectAllow')}
                    </Badge>
                  </Cell>
                  <Cell>
                    <StatusLight
                      size="S"
                      variant={grant.canRead ? (grant.denied ? 'negative' : 'positive') : 'neutral'}
                    >
                      {grant.canRead ? t('common.allowed') : t('common.denied')}
                    </StatusLight>
                  </Cell>
                  <Cell>
                    <StatusLight
                      size="S"
                      variant={
                        grant.canWrite ? (grant.denied ? 'negative' : 'positive') : 'neutral'
                      }
                    >
                      {grant.canWrite ? t('common.allowed') : t('common.denied')}
                    </StatusLight>
                  </Cell>
                </Row>
              )}
            </TableBody>
          </TableView>
        )}
      </section>

      <DialogContainer onDismiss={() => setActiveDialog(null)}>
        {activeDialog === 'create-space' ? (
          <CreateSpaceDialog
            accessEnabled={bootstrap.accessEnabled}
            onClose={() => setActiveDialog(null)}
            onCreated={() => refreshAccessQueries()}
          />
        ) : null}
        {activeDialog === 'create-user' ? (
          <CreateUserDialog
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
        {activeDialog === 'assign-device' ? (
          <AssignDeviceDialog
            users={access?.users ?? []}
            suggestedDevices={suggestedDevices}
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
        {activeDialog === 'grant' ? (
          <GrantAccessDialog
            spaceId={session.space}
            activePluginIds={bootstrap.activePluginIds}
            canManageSpaceGrants={Boolean(access?.canManageSpaceGrants)}
            supportsGroups={access?.permissionProviderId === 'group-policy'}
            ownedDevices={access?.ownedDevices ?? []}
            users={access?.users ?? []}
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
        {activeDialog === 'issue-key' ? (
          <IssueApiKeyDialog
            spaces={accessibleSpaces}
            onClose={() => setActiveDialog(null)}
            onIssued={(issued) => {
              setNewlyIssuedKey(issued);
              refreshAccessQueries();
            }}
          />
        ) : null}
      </DialogContainer>
    </>
  );
}

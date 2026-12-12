import type { ColorScheme } from '@lazytuihub/plugin-contract';
import {
  Badge,
  Button,
  Cell,
  Column,
  Content,
  Divider,
  Heading,
  InlineAlert,
  Row,
  SegmentedControl,
  SegmentedControlItem,
  StatusLight,
  Switch,
  Tab,
  TabList,
  TableBody,
  TableHeader,
  TableView,
  TabPanel,
  Tabs,
  Text,
  TextField,
} from '@react-spectrum/s2';
import Settings from '@react-spectrum/s2/icons/Settings';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useEffect, useState } from 'react';
import { ApiError, revokeSession } from '../services/apiClient';
import { appRouter } from '../services/router';
import { notifyHost, useShellStore } from '../state/shellStore';
import type { BootstrapResponse } from '../types/api';
import { PluginsSettingsTab } from './settings/PluginsSettingsTab';
import { StorageSettingsTab } from './settings/StorageSettingsTab';

interface SettingsViewProps {
  bootstrap: BootstrapResponse;
  initialTab?: string;
}

const VALID_TABS = new Set(['appearance', 'account', 'plugins', 'storage']);

const pageContainer = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
  padding: 24,
  maxWidth: '[1160px]',
  width: 'full',
  marginX: 'auto',
  boxSizing: 'border-box',
});

const headerGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
});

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

const tabPanelBody = style({
  paddingTop: 16,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

export function SettingsView({ bootstrap, initialTab }: SettingsViewProps) {
  const queryClient = useQueryClient();
  const colorScheme = useShellStore((state) => state.colorScheme);
  const setColorScheme = useShellStore((state) => state.setColorScheme);
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const setReducedMotion = useShellStore((state) => state.setReducedMotion);
  const selectedAccount = useShellStore((state) => state.selectedAccount);
  const setSelectedAccount = useShellStore((state) => state.setSelectedAccount);
  const clearSession = useShellStore((state) => state.clearSession);

  const normalizedInitial = initialTab && VALID_TABS.has(initialTab) ? initialTab : 'appearance';
  const [activeTab, setActiveTab] = useState<string>(normalizedInitial);
  const [accountDraft, setAccountDraft] = useState<string>(selectedAccount ?? '');
  const [signingOut, setSigningOut] = useState(false);

  useEffect(() => {
    if (initialTab && VALID_TABS.has(initialTab)) {
      setActiveTab(initialTab);
    }
  }, [initialTab]);

  useEffect(() => {
    setAccountDraft(selectedAccount ?? '');
  }, [selectedAccount]);

  const handleTabChange = (key: string | number) => {
    const next = String(key);
    if (!VALID_TABS.has(next)) {
      return;
    }
    setActiveTab(next);
    appRouter.navigate(`/settings/${next}`, { replace: true });
  };

  const handleSwitchAccount = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const target = accountDraft.trim() || null;
    setSelectedAccount(target);
    void queryClient.invalidateQueries();
    notifyHost({
      tone: 'info',
      title: 'Workspace account updated',
      description: target
        ? `Requests now send X-LazyTuiHub-Account: ${target}.`
        : 'Using your default personal account.',
    });
  };

  const handleSignOut = async () => {
    setSigningOut(true);
    try {
      await revokeSession();
    } catch (error) {
      notifyHost({
        tone: 'notice',
        title: 'Session revoke notice',
        description:
          error instanceof ApiError
            ? error.message
            : 'Cleared local session even though revoke request failed.',
      });
    } finally {
      clearSession('Signed out.');
      queryClient.clear();
      setSigningOut(false);
    }
  };

  const session = bootstrap.session;

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerGroup}>
          <Settings />
          <div>
            <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
              Settings
            </Heading>
            <Text styles={mutedText}>
              Configure workstation appearance, account session &amp; grants, plugins, and storage
              retention.
            </Text>
          </div>
        </header>

        <Tabs
          aria-label="Settings sections"
          selectedKey={activeTab}
          onSelectionChange={handleTabChange}
        >
          <TabList>
            <Tab id="appearance">Appearance</Tab>
            <Tab id="account">Account &amp; Grants</Tab>
            <Tab id="plugins">Plugins</Tab>
            <Tab id="storage">Storage &amp; DAO</Tab>
          </TabList>

          <TabPanel id="appearance">
            <div className={tabPanelBody}>
              <section className={sectionCard}>
                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      Color Scheme
                    </Heading>
                    <Text styles={mutedText}>
                      Applies live across the host shell, workflow canvas, and all mounted plugins.
                    </Text>
                  </div>
                  <SegmentedControl
                    aria-label="Color scheme"
                    selectedKey={colorScheme}
                    onSelectionChange={(key) => {
                      if (key === 'light' || key === 'dark') {
                        setColorScheme(key as ColorScheme);
                      }
                    }}
                  >
                    <SegmentedControlItem id="light">Light</SegmentedControlItem>
                    <SegmentedControlItem id="dark">Dark</SegmentedControlItem>
                  </SegmentedControl>
                </div>

                <Divider />

                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      Reduced Motion
                    </Heading>
                    <Text styles={mutedText}>
                      Minimizes transitions and animated effects across the host interface and
                      plugin contexts.
                    </Text>
                  </div>
                  <Switch isSelected={reducedMotion} onChange={setReducedMotion}>
                    Reduce motion
                  </Switch>
                </div>
              </section>
            </div>
          </TabPanel>

          <TabPanel id="account">
            <div className={tabPanelBody}>
              <section className={sectionCard}>
                <div className={rowBetween}>
                  <div>
                    <div className={inlineCluster}>
                      <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                        {session.username}
                      </Heading>
                      <Badge variant="informative" fillStyle="subtle">
                        Account: {session.account}
                      </Badge>
                      {session.ownsAccount ? (
                        <Badge variant="positive" fillStyle="subtle">
                          Owner
                        </Badge>
                      ) : null}
                      {session.canManageOperations ? (
                        <Badge variant="neutral" fillStyle="subtle">
                          Operations write
                        </Badge>
                      ) : null}
                    </div>
                    <Text styles={mutedText}>
                      {bootstrap.accessEnabled
                        ? session.expiresAt
                          ? `Session expires ${new Date(session.expiresAt).toLocaleString()}`
                          : 'Authenticated bearer session'
                        : 'Access control is disabled on this workspace (local mode).'}
                    </Text>
                  </div>

                  {bootstrap.accessEnabled ? (
                    <Button
                      variant="negative"
                      isPending={signingOut}
                      isDisabled={signingOut}
                      onPress={() => void handleSignOut()}
                    >
                      Sign Out
                    </Button>
                  ) : null}
                </div>

                {bootstrap.accessEnabled ? (
                  <>
                    <Divider />
                    <form onSubmit={handleSwitchAccount} className={accountForm}>
                      <TextField
                        label="Active account override (X-LazyTuiHub-Account)"
                        value={accountDraft}
                        onChange={setAccountDraft}
                        placeholder="Leave empty for personal account"
                        styles={style({ minWidth: '[280px]', flexGrow: 1 })}
                      />
                      <Button type="submit" variant="secondary">
                        Switch Account
                      </Button>
                      {selectedAccount ? (
                        <Button
                          variant="secondary"
                          fillStyle="outline"
                          onPress={() => {
                            setAccountDraft('');
                            setSelectedAccount(null);
                            void queryClient.invalidateQueries();
                          }}
                        >
                          Use Personal Account
                        </Button>
                      ) : null}
                    </form>
                  </>
                ) : null}
              </section>

              <section className={sectionCard}>
                <div className={rowBetween}>
                  <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                    URI Grants
                  </Heading>
                  <Badge variant="neutral" fillStyle="subtle">
                    {session.grants.length} grant(s)
                  </Badge>
                </div>

                {session.grants.length === 0 ? (
                  <InlineAlert variant="informative">
                    <Heading>No explicit URI grants</Heading>
                    <Content>
                      {session.ownsAccount
                        ? 'As the owner of this account, you have full implicit read/write access to account-scoped resources.'
                        : 'No explicit resource URI grants were issued for this account.'}
                    </Content>
                  </InlineAlert>
                ) : (
                  <TableView aria-label="Session URI grants" styles={style({ width: 'full' })}>
                    <TableHeader>
                      <Column id="uri" isRowHeader>
                        Resource URI
                      </Column>
                      <Column id="read">Read</Column>
                      <Column id="write">Write</Column>
                    </TableHeader>
                    <TableBody items={session.grants}>
                      {(grant) => (
                        <Row id={grant.uri} textValue={grant.uri}>
                          <Cell>
                            <span className={monoText}>{grant.uri}</span>
                          </Cell>
                          <Cell>
                            <StatusLight size="S" variant={grant.canRead ? 'positive' : 'neutral'}>
                              {grant.canRead ? 'Allowed' : 'No'}
                            </StatusLight>
                          </Cell>
                          <Cell>
                            <StatusLight size="S" variant={grant.canWrite ? 'positive' : 'neutral'}>
                              {grant.canWrite ? 'Allowed' : 'No'}
                            </StatusLight>
                          </Cell>
                        </Row>
                      )}
                    </TableBody>
                  </TableView>
                )}
              </section>
            </div>
          </TabPanel>

          <TabPanel id="plugins">
            <div className={tabPanelBody}>
              <PluginsSettingsTab />
            </div>
          </TabPanel>

          <TabPanel id="storage">
            <div className={tabPanelBody}>
              <StorageSettingsTab />
            </div>
          </TabPanel>
        </Tabs>
      </div>
    </div>
  );
}

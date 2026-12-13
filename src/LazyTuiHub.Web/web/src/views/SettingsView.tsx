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
import { useHostI18n } from '../i18n';
import { formatHostError, revokeSession } from '../services/apiClient';
import { appRouter } from '../services/router';
import { type LocalePreference, notifyHost, useShellStore } from '../state/shellStore';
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

function formatSessionExpiry(iso: string, locale: string): string {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(parsed);
}

export function SettingsView({ bootstrap, initialTab }: SettingsViewProps) {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();
  const colorScheme = useShellStore((state) => state.colorScheme);
  const setColorScheme = useShellStore((state) => state.setColorScheme);
  const localePreference = useShellStore((state) => state.localePreference);
  const setLocalePreference = useShellStore((state) => state.setLocalePreference);
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const setReducedMotion = useShellStore((state) => state.setReducedMotion);
  const developerMode = useShellStore((state) => state.developerMode);
  const setDeveloperMode = useShellStore((state) => state.setDeveloperMode);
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
      title: t('settings.account.accountUpdatedTitle'),
      description: target
        ? t('settings.account.accountUpdatedOverride', { account: target })
        : t('settings.account.accountUpdatedPersonal'),
    });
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

  const session = bootstrap.session;

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerGroup}>
          <Settings />
          <div>
            <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
              {t('settings.title')}
            </Heading>
            <Text styles={mutedText}>{t('settings.subtitle')}</Text>
          </div>
        </header>

        <Tabs
          aria-label={t('settings.tabsAria')}
          selectedKey={activeTab}
          onSelectionChange={handleTabChange}
        >
          <TabList>
            <Tab id="appearance">{t('settings.tab.appearance')}</Tab>
            <Tab id="account">{t('settings.tab.account')}</Tab>
            <Tab id="plugins">{t('settings.tab.plugins')}</Tab>
            <Tab id="storage">{t('settings.tab.storage')}</Tab>
          </TabList>

          <TabPanel id="appearance">
            <div className={tabPanelBody}>
              <section className={sectionCard}>
                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      {t('locale.label')}
                    </Heading>
                    <Text styles={mutedText}>{t('locale.description')}</Text>
                  </div>
                  <SegmentedControl
                    aria-label={t('locale.label')}
                    selectedKey={localePreference}
                    onSelectionChange={(key) => {
                      if (key === 'system' || key === 'en-US' || key === 'zh-CN') {
                        setLocalePreference(key as LocalePreference);
                      }
                    }}
                  >
                    <SegmentedControlItem id="system">{t('locale.system')}</SegmentedControlItem>
                    <SegmentedControlItem id="zh-CN">{t('locale.zhCN')}</SegmentedControlItem>
                    <SegmentedControlItem id="en-US">{t('locale.enUS')}</SegmentedControlItem>
                  </SegmentedControl>
                </div>

                <Divider />

                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      {t('settings.appearance.colorSchemeTitle')}
                    </Heading>
                    <Text styles={mutedText}>{t('settings.appearance.colorSchemeDesc')}</Text>
                  </div>
                  <SegmentedControl
                    aria-label={t('settings.appearance.colorSchemeAria')}
                    selectedKey={colorScheme}
                    onSelectionChange={(key) => {
                      if (key === 'light' || key === 'dark') {
                        setColorScheme(key as ColorScheme);
                      }
                    }}
                  >
                    <SegmentedControlItem id="light">
                      {t('settings.appearance.light')}
                    </SegmentedControlItem>
                    <SegmentedControlItem id="dark">
                      {t('settings.appearance.dark')}
                    </SegmentedControlItem>
                  </SegmentedControl>
                </div>

                <Divider />

                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      {t('settings.appearance.reducedMotionTitle')}
                    </Heading>
                    <Text styles={mutedText}>{t('settings.appearance.reducedMotionDesc')}</Text>
                  </div>
                  <Switch isSelected={reducedMotion} onChange={setReducedMotion}>
                    {t('settings.appearance.reducedMotionLabel')}
                  </Switch>
                </div>

                <Divider />

                <div className={rowBetween}>
                  <div>
                    <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                      {t('settings.appearance.developerModeTitle')}
                    </Heading>
                    <Text styles={mutedText}>{t('settings.appearance.developerModeDesc')}</Text>
                  </div>
                  <Switch isSelected={developerMode} onChange={setDeveloperMode}>
                    {t('settings.appearance.developerModeLabel')}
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
                        {t('settings.account.accountBadge', { account: session.account })}
                      </Badge>
                      {session.ownsAccount ? (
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
                              time: formatSessionExpiry(session.expireTime, locale),
                            })
                          : t('settings.account.authenticatedSession')
                        : t('settings.account.localMode')}
                    </Text>
                  </div>

                  {bootstrap.accessEnabled ? (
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
                    <form onSubmit={handleSwitchAccount} className={accountForm}>
                      <TextField
                        label={t('settings.account.overrideLabel')}
                        value={accountDraft}
                        onChange={setAccountDraft}
                        placeholder={t('settings.account.overridePlaceholder')}
                        styles={style({ minWidth: '[280px]', flexGrow: 1 })}
                      />
                      <Button type="submit" variant="secondary">
                        {t('settings.account.switchAccount')}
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
                          {t('shell.usePersonalAccount')}
                        </Button>
                      ) : null}
                    </form>
                  </>
                ) : null}
              </section>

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
                      {session.ownsAccount
                        ? t('settings.grants.emptyOwner')
                        : t('settings.grants.emptyOther')}
                    </Content>
                  </InlineAlert>
                ) : (
                  <TableView
                    aria-label={t('settings.grants.tableAria')}
                    styles={style({ width: 'full' })}
                  >
                    <TableHeader>
                      <Column id="uri" isRowHeader>
                        {t('settings.grants.colUri')}
                      </Column>
                      <Column id="read">{t('settings.grants.colRead')}</Column>
                      <Column id="write">{t('settings.grants.colWrite')}</Column>
                    </TableHeader>
                    <TableBody items={session.grants}>
                      {(grant) => (
                        <Row id={grant.uri} textValue={grant.uri}>
                          <Cell>
                            <span className={monoText}>{grant.uri}</span>
                          </Cell>
                          <Cell>
                            <StatusLight size="S" variant={grant.canRead ? 'positive' : 'neutral'}>
                              {grant.canRead ? t('common.allowed') : t('common.denied')}
                            </StatusLight>
                          </Cell>
                          <Cell>
                            <StatusLight size="S" variant={grant.canWrite ? 'positive' : 'neutral'}>
                              {grant.canWrite ? t('common.allowed') : t('common.denied')}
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

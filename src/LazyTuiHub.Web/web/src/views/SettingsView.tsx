import type { ColorScheme } from '@lazytuihub/plugin-contract';
import {
  Divider,
  Heading,
  SegmentedControl,
  SegmentedControlItem,
  Switch,
  Tab,
  TabList,
  TabPanel,
  Tabs,
  Text,
} from '@react-spectrum/s2';
import Settings from '@react-spectrum/s2/icons/Settings';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useEffect, useMemo, useState } from 'react';
import { useHostI18n } from '../i18n';
import { appRouter } from '../services/router';
import { type LocalePreference, useShellStore } from '../state/shellStore';
import type { BootstrapResponse } from '../types/api';
import { AccountSettingsTab } from './settings/AccountSettingsTab';
import { PluginsSettingsTab } from './settings/PluginsSettingsTab';
import { StorageSettingsTab } from './settings/StorageSettingsTab';

interface SettingsViewProps {
  bootstrap: BootstrapResponse;
  initialTab?: string;
}

const ADMIN_TABS = new Set(['appearance', 'account', 'plugins', 'storage']);
const USER_TABS = new Set(['appearance', 'account']);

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

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const tabPanelBody = style({
  paddingTop: 16,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

export function SettingsView({ bootstrap, initialTab }: SettingsViewProps) {
  const { t } = useHostI18n();
  const colorScheme = useShellStore((state) => state.colorScheme);
  const setColorScheme = useShellStore((state) => state.setColorScheme);
  const localePreference = useShellStore((state) => state.localePreference);
  const setLocalePreference = useShellStore((state) => state.setLocalePreference);
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const setReducedMotion = useShellStore((state) => state.setReducedMotion);
  const developerMode = useShellStore((state) => state.developerMode);
  const setDeveloperMode = useShellStore((state) => state.setDeveloperMode);

  const canManageOperations = bootstrap.session.canManageOperations;
  const allowedTabs = useMemo(
    () => (canManageOperations ? ADMIN_TABS : USER_TABS),
    [canManageOperations],
  );
  const normalizedInitial = initialTab && allowedTabs.has(initialTab) ? initialTab : 'appearance';
  const [activeTab, setActiveTab] = useState<string>(normalizedInitial);

  useEffect(() => {
    if (initialTab && allowedTabs.has(initialTab)) {
      setActiveTab(initialTab);
      return;
    }
    setActiveTab('appearance');
    appRouter.navigate('/settings/appearance', { replace: true });
  }, [allowedTabs, initialTab]);

  const handleTabChange = (key: string | number) => {
    const next = String(key);
    if (!allowedTabs.has(next)) {
      return;
    }
    setActiveTab(next);
    appRouter.navigate(`/settings/${next}`);
  };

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
            {canManageOperations ? <Tab id="plugins">{t('settings.tab.plugins')}</Tab> : null}
            {canManageOperations ? <Tab id="storage">{t('settings.tab.storage')}</Tab> : null}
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
              <AccountSettingsTab bootstrap={bootstrap} />
            </div>
          </TabPanel>

          {canManageOperations ? (
            <TabPanel id="plugins">
              <div className={tabPanelBody}>
                <PluginsSettingsTab />
              </div>
            </TabPanel>
          ) : null}

          {canManageOperations ? (
            <TabPanel id="storage">
              <div className={tabPanelBody}>
                <StorageSettingsTab />
              </div>
            </TabPanel>
          ) : null}
        </Tabs>
      </div>
    </div>
  );
}

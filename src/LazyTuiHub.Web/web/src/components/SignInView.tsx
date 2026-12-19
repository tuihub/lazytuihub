import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Form,
  Heading,
  InlineAlert,
  SegmentedControl,
  SegmentedControlItem,
  Text,
  TextField,
} from '@react-spectrum/s2';
import BrightnessContrast from '@react-spectrum/s2/icons/BrightnessContrast';
import Lock from '@react-spectrum/s2/icons/Lock';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type FormEvent, useState } from 'react';
import { useHostI18n } from '../i18n';
import { authenticateUser, formatHostError } from '../services/apiClient';
import { type LocalePreference, notifyHost, useShellStore } from '../state/shellStore';

import type { ClientAuthDescriptorInfo } from '../types/api';

interface SignInViewProps {
  clusterId: string;
  authDescriptor: ClientAuthDescriptorInfo;
  onAuthenticated(): void;
}

const pageShell = style({
  minHeight: 'screen',
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  padding: 24,
  boxSizing: 'border-box',
  backgroundColor: 'layer-1',
});

const card = style({
  width: 'full',
  maxWidth: '[420px]',
  backgroundColor: 'base',
  borderRadius: 'xl',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  boxShadow: 'elevated',
  padding: 32,
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
  boxSizing: 'border-box',
});

const headerRow = style({
  display: 'flex',
  alignItems: 'start',
  justifyContent: 'space-between',
  gap: 12,
});

const titleBlock = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 4,
});

const metaRow = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const formStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
  width: 'full',
});

const submitRow = style({
  display: 'flex',
  justifyContent: 'end',
  marginTop: 8,
});

const subtleText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

export function SignInView({ clusterId, authDescriptor, onAuthenticated }: SignInViewProps) {
  const { locale, t } = useHostI18n();
  const colorScheme = useShellStore((state) => state.colorScheme);
  const toggleColorScheme = useShellStore((state) => state.toggleColorScheme);
  const localePreference = useShellStore((state) => state.localePreference);
  const setLocalePreference = useShellStore((state) => state.setLocalePreference);
  const authNotice = useShellStore((state) => state.authNotice);
  const setCredentials = useShellStore((state) => state.setCredentials);

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [accountOverride, setAccountOverride] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [signInError, setSignInError] = useState<
    { kind: 'missing-credentials' } | { kind: 'api'; error: unknown } | null
  >(null);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedUser = username.trim();
    if (!trimmedUser || !password) {
      setSignInError({ kind: 'missing-credentials' });
      return;
    }

    setSubmitting(true);
    setSignInError(null);
    try {
      const response = await authenticateUser(trimmedUser, password);
      const selectedSpace = accountOverride.trim() || null;
      setCredentials(response.token, selectedSpace);
      notifyHost({
        tone: 'positive',
        title: t('auth.signedInToastTitle'),
        description: selectedSpace
          ? t('auth.signedInToastDescWithAccount', {
              username: trimmedUser,
              account: selectedSpace,
            })
          : t('auth.signedInToastDesc', { username: trimmedUser }),
      });
      onAuthenticated();
    } catch (error) {
      setSignInError({ kind: 'api', error });
    } finally {
      setSubmitting(false);
    }
  };

  const authNoticeText =
    authNotice === 'session_expired'
      ? t('auth.notice.sessionExpired')
      : authNotice === 'signed_out'
        ? t('auth.notice.signedOut')
        : null;

  const errorMessage =
    signInError?.kind === 'missing-credentials'
      ? t('auth.missingCredentials')
      : signInError?.kind === 'api'
        ? formatHostError(signInError.error, t, t('auth.signInFailedFallback'), locale)
        : null;

  return (
    <main className={pageShell}>
      <section className={card} aria-label={t('auth.signInRegion')}>
        <div className={headerRow}>
          <div className={titleBlock}>
            <div className={metaRow}>
              <Lock />
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                {t('common.appName')}
              </Heading>
            </div>
            <div className={metaRow}>
              <span className={subtleText}>{t('auth.workspace')}</span>
              <Badge variant="neutral" fillStyle="subtle">
                {clusterId}
              </Badge>
            </div>
          </div>
          <ActionButton
            isQuiet
            aria-label={
              colorScheme === 'light' ? t('theme.switchToDark') : t('theme.switchToLight')
            }
            onPress={toggleColorScheme}
          >
            <BrightnessContrast />
          </ActionButton>
        </div>

        <SegmentedControl
          aria-label={t('locale.label')}
          isJustified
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

        <Divider />

        {authNoticeText ? (
          <InlineAlert variant="notice">
            <Heading>{t('auth.sessionNoticeHeading')}</Heading>
            <Content>{authNoticeText}</Content>
          </InlineAlert>
        ) : null}

        {errorMessage ? (
          <InlineAlert variant="negative">
            <Heading>{t('auth.signInFailedHeading')}</Heading>
            <Content>{errorMessage}</Content>
          </InlineAlert>
        ) : null}

        {authDescriptor.mode === 'redirect' && authDescriptor.loginUri ? (
          <div className={formStack}>
            <InlineAlert variant="informative">
              <Heading>{authDescriptor.displayName || t('auth.ssoHeading')}</Heading>
              <Content>{t('auth.ssoRedirectNotice')}</Content>
            </InlineAlert>
            <div className={submitRow}>
              <Button
                variant="accent"
                onPress={() => {
                  window.location.assign(authDescriptor.loginUri);
                }}
              >
                {t('auth.continueWithSso')}
              </Button>
            </div>
          </div>
        ) : authDescriptor.mode === 'none' ? (
          <div className={formStack}>
            <InlineAlert variant="notice">
              <Heading>{authDescriptor.displayName || t('auth.proxyRequiredHeading')}</Heading>
              <Content>{t('auth.proxyRequiredBody')}</Content>
            </InlineAlert>
            <div className={submitRow}>
              <Button variant="accent" onPress={onAuthenticated}>
                {t('common.retry')}
              </Button>
            </div>
          </div>
        ) : (
          <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
            <div className={formStack}>
              <TextField
                label={t('auth.usernameLabel')}
                value={username}
                onChange={setUsername}
                autoComplete="username"
                isRequired
                autoFocus
                isDisabled={submitting}
                styles={style({ width: 'full' })}
              />
              <TextField
                label={t('auth.passwordLabel')}
                type="password"
                value={password}
                onChange={setPassword}
                autoComplete="current-password"
                isRequired
                isDisabled={submitting}
                styles={style({ width: 'full' })}
              />
              <TextField
                label={t('auth.accountOptionalLabel')}
                value={accountOverride}
                onChange={setAccountOverride}
                placeholder={t('auth.accountOptionalPlaceholder')}
                description={t('auth.accountOptionalDescription')}
                isDisabled={submitting}
                styles={style({ width: 'full' })}
              />
              <div className={submitRow}>
                <Button
                  type="submit"
                  variant="accent"
                  isPending={submitting}
                  isDisabled={submitting || !username.trim() || !password}
                >
                  {t('auth.signInButton')}
                </Button>
              </div>
            </div>
          </Form>
        )}

        <Text styles={subtleText}>{t('auth.sessionFooterNote')}</Text>
      </section>
    </main>
  );
}

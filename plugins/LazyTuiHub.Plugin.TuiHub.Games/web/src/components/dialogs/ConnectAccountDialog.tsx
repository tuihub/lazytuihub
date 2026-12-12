import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Link,
  Picker,
  PickerItem,
  ProgressCircle,
  Text,
  TextField,
} from '@react-spectrum/s2';
import KeyIcon from '@react-spectrum/s2/icons/Key';
import OpenInIcon from '@react-spectrum/s2/icons/OpenIn';
import UserAddIcon from '@react-spectrum/s2/icons/UserAdd';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useCallback, useEffect, useState } from 'react';
import type { GamesApi } from '../../api';
import { formatCredentialLabel, formatProviderName, getSafeExternalUrl } from '../../format';
import { formatGamesError, useGamesI18n } from '../../i18n';
import type { GamesOverview, ProviderInfo } from '../../types';

interface ConnectAccountDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly defaultProvider?: string;
  readonly onClose: () => void;
}

interface PendingAuthState {
  readonly pendingId: string;
  readonly authorizationUri: string;
  readonly provider: string;
}

const dialogSubheadingStyle = style({
  margin: 0,
  font: 'heading-xs',
  color: 'heading',
});

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const pendingCardStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  padding: 16,
  borderRadius: 'lg',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-300',
  backgroundColor: 'layer-1',
});

export function ConnectAccountDialog({
  api,
  context,
  overview,
  defaultProvider,
  onClose,
}: ConnectAccountDialogProps) {
  const { t } = useGamesI18n();
  const queryClient = useQueryClient();
  const providers = overview?.providers ?? [];

  const initialProvider =
    (defaultProvider && providers.some((p) => p.id === defaultProvider) ? defaultProvider : null) ??
    providers[0]?.id ??
    '';

  const [providerId, setProviderId] = useState(initialProvider);
  const [personalToken, setPersonalToken] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [pendingAuth, setPendingAuth] = useState<PendingAuthState | null>(null);
  const [copiedUrl, setCopiedUrl] = useState(false);

  const selectedProvider: ProviderInfo | null =
    providers.find((item) => item.id === providerId) ?? null;

  const invalidateSources = useCallback(async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
    ]);
  }, [queryClient]);

  useEffect(() => {
    if (!pendingAuth) return;
    let stopped = false;
    let timerId: number | undefined;
    const controller = new AbortController();

    const poll = async () => {
      if (stopped) return;
      try {
        const result = await api.getPendingConnection(pendingAuth.pendingId, controller.signal);
        if (stopped) return;
        if (result.status === 'connected') {
          await invalidateSources();
          if (stopped) return;
          context.notify({
            tone: 'positive',
            title: t('games.connect.toastConnectedTitle', {
              name: result.origin?.label ?? formatProviderName(pendingAuth.provider, t),
            }),
            description: t('games.connect.toastCompleteDesc'),
          });
          setPendingAuth(null);
          onClose();
          return;
        }
        if (result.status === 'failed') {
          await invalidateSources();
          if (stopped) return;
          setPendingAuth(null);
          setErrorMessage(result.error || t('games.connect.pendingFailed'));
          return;
        }
      } catch (error) {
        if (stopped || controller.signal.aborted) return;
        setPendingAuth(null);
        setErrorMessage(formatGamesError(error, t, t('games.connect.pendingLost')));
        return;
      }
      if (!stopped) {
        timerId = window.setTimeout(poll, 1500);
      }
    };

    timerId = window.setTimeout(poll, 1200);
    return () => {
      stopped = true;
      controller.abort();
      if (timerId !== undefined) window.clearTimeout(timerId);
    };
  }, [api, context, invalidateSources, onClose, pendingAuth, t]);

  const bindMutation = useMutation({
    mutationFn: async () => {
      if (!selectedProvider) {
        throw new Error(t('games.connect.selectProviderError'));
      }
      return api.bindConnection(
        selectedProvider.id,
        selectedProvider.usesToken ? personalToken.trim() : undefined,
      );
    },
    onSuccess: async (attempt) => {
      if (attempt.status === 'pending' && attempt.pendingId && attempt.authorizationUri) {
        setErrorMessage(null);
        setCopiedUrl(false);
        setPendingAuth({
          pendingId: attempt.pendingId,
          authorizationUri: attempt.authorizationUri,
          provider: providerId,
        });
        return;
      }
      await invalidateSources();
      context.notify({
        tone: 'positive',
        title: t('games.connect.toastConnectedTitle', {
          name: attempt.origin?.label ?? formatProviderName(providerId, t),
        }),
        description: selectedProvider?.autoSync
          ? t('games.connect.toastAutoSyncDesc')
          : t('games.connect.toastManualSyncDesc'),
      });
      onClose();
    },
    onError: async (error) => {
      // Refresh overview in case the account connected before an immediate sync failed.
      await invalidateSources();
      setErrorMessage(formatGamesError(error, t, t('games.connect.errorFallback')));
    },
  });

  const credentialLabel = selectedProvider
    ? formatCredentialLabel(selectedProvider.credentialLabel, t)
    : t('games.credential.personalAccessToken');

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    if (!selectedProvider) return;
    if (selectedProvider.usesToken && !personalToken.trim()) {
      setErrorMessage(t('games.connect.enterCredential', { label: credentialLabel }));
      return;
    }
    setErrorMessage(null);
    bindMutation.mutate();
  };

  const handleCopyAuthUrl = async () => {
    if (!pendingAuth) return;
    try {
      await navigator.clipboard.writeText(pendingAuth.authorizationUri);
      setCopiedUrl(true);
    } catch {
      context.notify({
        tone: 'info',
        title: t('games.connect.copyUnavailableTitle'),
        description: t('games.connect.copyUnavailableDesc'),
      });
    }
  };

  const safeSignInPage = getSafeExternalUrl(selectedProvider?.loginUri);
  const safeAuthUrl = getSafeExternalUrl(pendingAuth?.authorizationUri);

  return (
    <Dialog size="M">
      <Heading slot="title">{t('games.connect.title')}</Heading>
      <Content>
        {pendingAuth ? (
          <div className={formStackStyle}>
            <div className={pendingCardStyle}>
              <div className="games-dialog-loading">
                <ProgressCircle
                  aria-label={t('games.connect.waitingAria')}
                  isIndeterminate
                  size="S"
                />
                <h4 className={dialogSubheadingStyle}>
                  {t('games.connect.pendingTitle', {
                    provider: formatProviderName(pendingAuth.provider, t),
                  })}
                </h4>
              </div>
              <Text>{t('games.connect.pendingBody')}</Text>
              {safeAuthUrl ? (
                <div className="games-auth-link-box">
                  <Link href={safeAuthUrl} target="_blank" rel="noopener noreferrer">
                    <OpenInIcon />
                    <span>{t('games.connect.openAuthPage')}</span>
                  </Link>
                  <div className="games-obs-path games-mono">{safeAuthUrl}</div>
                  <div>
                    <ActionButton size="S" onPress={handleCopyAuthUrl}>
                      <Text>
                        {copiedUrl ? t('games.connect.copiedLink') : t('games.connect.copyLink')}
                      </Text>
                    </ActionButton>
                  </div>
                </div>
              ) : null}
            </div>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className={formStackStyle}>
            <Text>{t('games.connect.intro')}</Text>

            <Picker
              label={t('games.connect.providerLabel')}
              selectedKey={providerId}
              isDisabled={providers.length === 0 || bindMutation.isPending}
              onSelectionChange={(key) => {
                if (key) {
                  setProviderId(String(key));
                  setPersonalToken('');
                  setErrorMessage(null);
                }
              }}
            >
              {providers.map((item) => (
                <PickerItem key={item.id} id={item.id}>
                  {formatProviderName(item.id, t)}
                </PickerItem>
              ))}
            </Picker>

            {selectedProvider?.usesToken ? (
              <>
                <TextField
                  label={credentialLabel}
                  type="password"
                  autoComplete="off"
                  isRequired
                  value={personalToken}
                  onChange={(next) => {
                    setPersonalToken(next);
                    if (errorMessage) setErrorMessage(null);
                  }}
                />
                {safeSignInPage ? (
                  <span className="games-field-hint">
                    <Link href={safeSignInPage} target="_blank" rel="noopener noreferrer">
                      {t('games.connect.manageTokenLink', {
                        provider: formatProviderName(selectedProvider.id, t),
                      })}
                    </Link>
                  </span>
                ) : null}
              </>
            ) : selectedProvider ? (
              <InlineAlert variant="informative">
                <Heading>{t('games.connect.browserAuthHeading')}</Heading>
                <Text>
                  {t('games.connect.browserAuthBody', {
                    provider: formatProviderName(selectedProvider.id, t),
                  })}
                </Text>
              </InlineAlert>
            ) : (
              <InlineAlert variant="notice">
                <Heading>{t('games.connect.noProvidersHeading')}</Heading>
                <Text>{t('games.connect.noProvidersBody')}</Text>
              </InlineAlert>
            )}

            {errorMessage ? (
              <InlineAlert variant="negative">
                <Heading>{t('games.connect.errorHeading')}</Heading>
                <Text>{errorMessage}</Text>
              </InlineAlert>
            ) : null}
          </form>
        )}
      </Content>
      <ButtonGroup>
        {pendingAuth ? (
          <Button
            variant="secondary"
            onPress={() => {
              setPendingAuth(null);
              setErrorMessage(t('games.connect.cancelledError'));
            }}
          >
            {t('games.connect.cancelSignIn')}
          </Button>
        ) : (
          <>
            <Button variant="secondary" onPress={onClose}>
              {t('games.common.cancel')}
            </Button>
            <Button
              variant="accent"
              isDisabled={!selectedProvider || bindMutation.isPending}
              onPress={() => handleSubmit()}
            >
              {selectedProvider?.usesToken ? <KeyIcon /> : <UserAddIcon />}
              <Text>
                {bindMutation.isPending
                  ? t('games.connect.connecting')
                  : t('games.connect.connectButton')}
              </Text>
            </Button>
          </>
        )}
      </ButtonGroup>
    </Dialog>
  );
}

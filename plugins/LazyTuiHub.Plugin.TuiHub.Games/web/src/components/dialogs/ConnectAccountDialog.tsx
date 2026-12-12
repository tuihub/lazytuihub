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
import { type GamesApi, getErrorMessage } from '../../api';
import { formatProviderName, getSafeExternalUrl } from '../../format';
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
  readonly authorizationUrl: string;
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
            title: `Connected ${result.origin?.label ?? formatProviderName(pendingAuth.provider)}`,
            description: 'Account authorization completed.',
          });
          setPendingAuth(null);
          onClose();
          return;
        }
        if (result.status === 'failed') {
          await invalidateSources();
          if (stopped) return;
          setPendingAuth(null);
          setErrorMessage(result.error || 'Account sign-in did not complete.');
          return;
        }
      } catch (error) {
        if (stopped || controller.signal.aborted) return;
        setPendingAuth(null);
        setErrorMessage(getErrorMessage(error, 'Lost track of pending sign-in session.'));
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
  }, [api, context, invalidateSources, onClose, pendingAuth]);

  const bindMutation = useMutation({
    mutationFn: async () => {
      if (!selectedProvider) {
        throw new Error('Select a platform provider first.');
      }
      return api.bindConnection(
        selectedProvider.id,
        selectedProvider.usesToken ? personalToken.trim() : undefined,
      );
    },
    onSuccess: async (attempt) => {
      if (attempt.status === 'pending' && attempt.pendingId && attempt.authorizationUrl) {
        setErrorMessage(null);
        setCopiedUrl(false);
        setPendingAuth({
          pendingId: attempt.pendingId,
          authorizationUrl: attempt.authorizationUrl,
          provider: providerId,
        });
        return;
      }
      await invalidateSources();
      context.notify({
        tone: 'positive',
        title: `Connected ${attempt.origin?.label ?? formatProviderName(providerId)}`,
        description: selectedProvider?.syncOnConnect
          ? 'Initial library synchronization completed.'
          : 'You can sync this account anytime from Sources & Folders.',
      });
      onClose();
    },
    onError: async (error) => {
      // Refresh overview in case the account connected before an immediate sync failed.
      await invalidateSources();
      setErrorMessage(getErrorMessage(error, 'Failed to connect account.'));
    },
  });

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    if (!selectedProvider) return;
    if (selectedProvider.usesToken && !personalToken.trim()) {
      setErrorMessage(`Enter your ${selectedProvider.credentialLabel.toLowerCase()}.`);
      return;
    }
    setErrorMessage(null);
    bindMutation.mutate();
  };

  const handleCopyAuthUrl = async () => {
    if (!pendingAuth) return;
    try {
      await navigator.clipboard.writeText(pendingAuth.authorizationUrl);
      setCopiedUrl(true);
    } catch {
      context.notify({
        tone: 'info',
        title: 'Copy unavailable',
        description: 'Open or copy the authorization link directly from the dialog.',
      });
    }
  };

  const safeSignInPage = getSafeExternalUrl(selectedProvider?.signInPage);
  const safeAuthUrl = getSafeExternalUrl(pendingAuth?.authorizationUrl);

  return (
    <Dialog size="M">
      <Heading slot="title">Connect Account</Heading>
      <Content>
        {pendingAuth ? (
          <div className={formStackStyle}>
            <div className={pendingCardStyle}>
              <div className="games-dialog-loading">
                <ProgressCircle aria-label="Waiting for authorization" isIndeterminate size="S" />
                <h4 className={dialogSubheadingStyle}>
                  Waiting for {formatProviderName(pendingAuth.provider)} sign-in…
                </h4>
              </div>
              <Text>
                Complete authorization in your browser. This dialog checks automatically until
                sign-in succeeds, fails, or is cancelled.
              </Text>
              {safeAuthUrl ? (
                <div className="games-auth-link-box">
                  <Link href={safeAuthUrl} target="_blank" rel="noopener noreferrer">
                    <OpenInIcon />
                    <span>Open authorization page</span>
                  </Link>
                  <div className="games-obs-path games-mono">{safeAuthUrl}</div>
                  <div>
                    <ActionButton size="S" onPress={handleCopyAuthUrl}>
                      <Text>{copiedUrl ? 'Copied link' : 'Copy link'}</Text>
                    </ActionButton>
                  </div>
                </div>
              ) : null}
            </div>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className={formStackStyle}>
            <Text>
              Link a gaming platform account to synchronize owned games, activity, and playtime.
            </Text>

            <Picker
              label="Platform provider"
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
                  {formatProviderName(item.id)}
                </PickerItem>
              ))}
            </Picker>

            {selectedProvider?.usesToken ? (
              <TextField
                label={selectedProvider.credentialLabel || 'Personal access token'}
                type="password"
                autoComplete="off"
                isRequired
                value={personalToken}
                onChange={(next) => {
                  setPersonalToken(next);
                  if (errorMessage) setErrorMessage(null);
                }}
                description={
                  safeSignInPage ? (
                    <span>
                      Manage or create a token on{' '}
                      <Link href={safeSignInPage} target="_blank" rel="noopener noreferrer">
                        {formatProviderName(selectedProvider.id)}
                      </Link>
                      .
                    </span>
                  ) : undefined
                }
              />
            ) : selectedProvider ? (
              <InlineAlert variant="informative">
                <Heading>Browser authorization</Heading>
                <Text>
                  {formatProviderName(selectedProvider.id)} signs in through an external browser
                  window. Clicking Connect will generate an authorization link and wait for
                  confirmation.
                </Text>
              </InlineAlert>
            ) : (
              <InlineAlert variant="notice">
                <Heading>No account providers active</Heading>
                <Text>
                  Enable a platform provider plugin (such as Steam, Bangumi, or VNDB) in Settings to
                  connect accounts.
                </Text>
              </InlineAlert>
            )}

            {errorMessage ? (
              <InlineAlert variant="negative">
                <Heading>Connection notice</Heading>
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
              setErrorMessage('Sign-in was cancelled before confirmation.');
            }}
          >
            Cancel sign-in
          </Button>
        ) : (
          <>
            <Button variant="secondary" onPress={onClose}>
              Cancel
            </Button>
            <Button
              variant="accent"
              isDisabled={!selectedProvider || bindMutation.isPending}
              onPress={() => handleSubmit()}
            >
              {selectedProvider?.usesToken ? <KeyIcon /> : <UserAddIcon />}
              <Text>{bindMutation.isPending ? 'Connecting…' : 'Connect'}</Text>
            </Button>
          </>
        )}
      </ButtonGroup>
    </Dialog>
  );
}

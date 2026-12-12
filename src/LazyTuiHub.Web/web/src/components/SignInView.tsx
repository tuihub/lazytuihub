import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Form,
  Heading,
  InlineAlert,
  Text,
  TextField,
} from '@react-spectrum/s2';
import BrightnessContrast from '@react-spectrum/s2/icons/BrightnessContrast';
import Lock from '@react-spectrum/s2/icons/Lock';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type FormEvent, useState } from 'react';
import { ApiError, authenticateUser } from '../services/apiClient';
import { notifyHost, useShellStore } from '../state/shellStore';

interface SignInViewProps {
  clusterId: string;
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

export function SignInView({ clusterId, onAuthenticated }: SignInViewProps) {
  const colorScheme = useShellStore((state) => state.colorScheme);
  const toggleColorScheme = useShellStore((state) => state.toggleColorScheme);
  const authNotice = useShellStore((state) => state.authNotice);
  const setCredentials = useShellStore((state) => state.setCredentials);

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [accountOverride, setAccountOverride] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedUser = username.trim();
    if (!trimmedUser || !password) {
      setErrorMessage('Enter both your username and password.');
      return;
    }

    setSubmitting(true);
    setErrorMessage(null);
    try {
      const response = await authenticateUser(trimmedUser, password);
      const selectedAccount = accountOverride.trim() || null;
      setCredentials(response.token, selectedAccount);
      notifyHost({
        tone: 'positive',
        title: 'Signed in',
        description: `Connected as ${trimmedUser}${selectedAccount ? ` (${selectedAccount})` : ''}.`,
      });
      onAuthenticated();
    } catch (error) {
      if (error instanceof ApiError) {
        setErrorMessage(error.message);
      } else if (error instanceof Error) {
        setErrorMessage(error.message);
      } else {
        setErrorMessage('Sign-in failed. Verify your credentials and try again.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <main className={pageShell}>
      <section className={card} aria-label="Sign in to LazyTuiHub">
        <div className={headerRow}>
          <div className={titleBlock}>
            <div className={metaRow}>
              <Lock />
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                LazyTuiHub
              </Heading>
            </div>
            <div className={metaRow}>
              <span className={subtleText}>Workspace</span>
              <Badge variant="neutral" fillStyle="subtle">
                {clusterId}
              </Badge>
            </div>
          </div>
          <ActionButton
            isQuiet
            aria-label={`Switch to ${colorScheme === 'light' ? 'dark' : 'light'} theme`}
            onPress={toggleColorScheme}
          >
            <BrightnessContrast />
          </ActionButton>
        </div>

        <Divider />

        {authNotice ? (
          <InlineAlert variant="notice">
            <Heading>Session notice</Heading>
            <Content>{authNotice}</Content>
          </InlineAlert>
        ) : null}

        {errorMessage ? (
          <InlineAlert variant="negative">
            <Heading>Sign-in failed</Heading>
            <Content>{errorMessage}</Content>
          </InlineAlert>
        ) : null}

        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={formStack}>
            <TextField
              label="Username"
              value={username}
              onChange={setUsername}
              autoComplete="username"
              isRequired
              autoFocus
              isDisabled={submitting}
              styles={style({ width: 'full' })}
            />
            <TextField
              label="Password"
              type="password"
              value={password}
              onChange={setPassword}
              autoComplete="current-password"
              isRequired
              isDisabled={submitting}
              styles={style({ width: 'full' })}
            />
            <TextField
              label="Account (optional)"
              value={accountOverride}
              onChange={setAccountOverride}
              placeholder="Default personal account"
              description="Optional X-LazyTuiHub-Account header for shared workspaces."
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
                Sign in
              </Button>
            </div>
          </div>
        </Form>

        <Text styles={subtleText}>
          Credentials issue a revocable bearer session via SessionService.
        </Text>
      </section>
    </main>
  );
}

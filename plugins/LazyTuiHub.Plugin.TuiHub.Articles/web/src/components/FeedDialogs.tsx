import {
  AlertDialog,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  DialogContainer,
  Form,
  Heading,
  InlineAlert,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type FormEvent, useState } from 'react';
import { createUuidV4, formatApiError } from '../api';
import { isSafeExternalUrl } from '../sanitize';
import type { ActiveDialog, Feed } from '../types';

export interface FeedDialogsProps {
  dialog: ActiveDialog;
  isAdding: boolean;
  isRenaming: boolean;
  isDeleting: boolean;
  onDismiss: () => void;
  onAddFeed: (input: { uri: string; displayName: string; requestId: string }) => Promise<unknown>;
  onRenameFeed: (input: { feed: Feed; displayName: string }) => Promise<unknown>;
  onDeleteFeed: (feed: Feed) => Promise<unknown>;
}

const fullField = style({
  width: 'full',
});

function AddFeedDialogContent({
  isSubmitting,
  onCancel,
  onSubmitFeed,
}: {
  isSubmitting: boolean;
  onCancel: () => void;
  onSubmitFeed: (input: {
    uri: string;
    displayName: string;
    requestId: string;
  }) => Promise<unknown>;
}) {
  const [uri, setUri] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [requestId, setRequestId] = useState<string>(() => createUuidV4());
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleUriChange = (next: string) => {
    setUri(next);
    setRequestId(createUuidV4());
    if (errorMessage) {
      setErrorMessage(null);
    }
  };

  const handleNameChange = (next: string) => {
    setDisplayName(next);
    setRequestId(createUuidV4());
    if (errorMessage) {
      setErrorMessage(null);
    }
  };

  const submit = async () => {
    if (isSubmitting) {
      return;
    }
    const safeUrl = isSafeExternalUrl(uri);
    if (!safeUrl) {
      setErrorMessage('Enter a valid http:// or https:// feed URL.');
      return;
    }
    setErrorMessage(null);
    try {
      await onSubmitFeed({
        uri: uri.trim(),
        displayName: displayName.trim(),
        requestId,
      });
    } catch (error) {
      setErrorMessage(formatApiError(error, 'Could not add feed.'));
    }
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    void submit();
  };

  return (
    <Dialog size="M" isKeyboardDismissDisabled={isSubmitting}>
      <Heading slot="title">Add Feed</Heading>
      <Content>
        <Form styles={fullField} onSubmit={handleSubmit}>
          <TextField
            label="Feed URL"
            type="url"
            placeholder="https://example.com/feed.xml"
            isRequired
            autoFocus
            isDisabled={isSubmitting}
            styles={fullField}
            value={uri}
            onChange={handleUriChange}
          />
          <TextField
            label="Display name"
            placeholder="Optional label — defaults to feed title"
            isDisabled={isSubmitting}
            styles={fullField}
            value={displayName}
            onChange={handleNameChange}
          />
          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>Could not add subscription</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={isSubmitting} onPress={onCancel}>
          Cancel
        </Button>
        <Button
          variant="accent"
          isPending={isSubmitting}
          isDisabled={uri.trim().length === 0}
          onPress={() => void submit()}
        >
          Add & Refresh
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

function RenameFeedDialogContent({
  feed,
  isSubmitting,
  onCancel,
  onSubmitRename,
}: {
  feed: Feed;
  isSubmitting: boolean;
  onCancel: () => void;
  onSubmitRename: (input: { feed: Feed; displayName: string }) => Promise<unknown>;
}) {
  const [displayName, setDisplayName] = useState(feed.displayName);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const submit = async () => {
    if (isSubmitting) {
      return;
    }
    setErrorMessage(null);
    try {
      await onSubmitRename({ feed, displayName: displayName.trim() });
    } catch (error) {
      setErrorMessage(formatApiError(error, 'Could not rename subscription.'));
    }
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    void submit();
  };

  return (
    <Dialog size="S" isKeyboardDismissDisabled={isSubmitting}>
      <Heading slot="title">Rename Subscription</Heading>
      <Content>
        <Form styles={fullField} onSubmit={handleSubmit}>
          <TextField
            label="Display name"
            description="Leave blank to fall back to the fetched feed title or host."
            autoFocus
            isDisabled={isSubmitting}
            styles={fullField}
            value={displayName}
            onChange={(value) => {
              setDisplayName(value);
              if (errorMessage) {
                setErrorMessage(null);
              }
            }}
          />
          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>Could not rename</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={isSubmitting} onPress={onCancel}>
          Cancel
        </Button>
        <Button variant="accent" isPending={isSubmitting} onPress={() => void submit()}>
          Save
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

export function FeedDialogs({
  dialog,
  isAdding,
  isRenaming,
  isDeleting,
  onDismiss,
  onAddFeed,
  onRenameFeed,
  onDeleteFeed,
}: FeedDialogsProps) {
  const isBusy = isAdding || isRenaming || isDeleting;

  return (
    <DialogContainer
      onDismiss={() => {
        if (!isBusy) {
          onDismiss();
        }
      }}
    >
      {dialog?.kind === 'add-feed' ? (
        <AddFeedDialogContent
          isSubmitting={isAdding}
          onCancel={onDismiss}
          onSubmitFeed={onAddFeed}
        />
      ) : dialog?.kind === 'rename-feed' ? (
        <RenameFeedDialogContent
          key={dialog.feed.name}
          feed={dialog.feed}
          isSubmitting={isRenaming}
          onCancel={onDismiss}
          onSubmitRename={onRenameFeed}
        />
      ) : dialog?.kind === 'unsubscribe-feed' ? (
        <AlertDialog
          variant="destructive"
          title={`Unsubscribe from ${dialog.feed.displayName || dialog.feed.uri}?`}
          cancelLabel="Cancel"
          primaryActionLabel="Unsubscribe"
          autoFocusButton="cancel"
          isPrimaryActionDisabled={isDeleting}
          onCancel={onDismiss}
          onPrimaryAction={() => {
            void onDeleteFeed(dialog.feed);
          }}
        >
          This feed will stop checking for new entries. Previously collected articles remain
          readable in Reader.
        </AlertDialog>
      ) : null}
    </DialogContainer>
  );
}

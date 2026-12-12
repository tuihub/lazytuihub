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
import { createUuidV4 } from '../api';
import { formatReaderError, useReaderI18n } from '../i18n';
import { isSafeExternalUrl } from '../sanitize';
import type { ActiveDialog, Feed } from '../types';

interface FeedDialogsProps {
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
  const { t } = useReaderI18n();
  const [uri, setUri] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [requestId, setRequestId] = useState<string>(() => createUuidV4());
  const [submitError, setSubmitError] = useState<
    { kind: 'invalid-url' } | { kind: 'api'; error: unknown } | null
  >(null);

  const handleUriChange = (next: string) => {
    setUri(next);
    setRequestId(createUuidV4());
    if (submitError) {
      setSubmitError(null);
    }
  };

  const handleNameChange = (next: string) => {
    setDisplayName(next);
    setRequestId(createUuidV4());
    if (submitError) {
      setSubmitError(null);
    }
  };

  const submit = async () => {
    if (isSubmitting) {
      return;
    }
    const safeUrl = isSafeExternalUrl(uri);
    if (!safeUrl) {
      setSubmitError({ kind: 'invalid-url' });
      return;
    }
    setSubmitError(null);
    try {
      await onSubmitFeed({
        uri: uri.trim(),
        displayName: displayName.trim(),
        requestId,
      });
    } catch (error) {
      setSubmitError({ kind: 'api', error });
    }
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    void submit();
  };

  const errorMessage =
    submitError?.kind === 'invalid-url'
      ? t('reader.dialog.add.invalidUrl')
      : submitError?.kind === 'api'
        ? formatReaderError(submitError.error, t, t('reader.dialog.add.errorFallback'))
        : null;

  return (
    <Dialog size="M" isKeyboardDismissDisabled={isSubmitting}>
      <Heading slot="title">{t('reader.dialog.add.title')}</Heading>
      <Content>
        <Form styles={fullField} onSubmit={handleSubmit}>
          <TextField
            label={t('reader.dialog.add.urlLabel')}
            type="url"
            placeholder={t('reader.dialog.add.urlPlaceholder')}
            isRequired
            autoFocus
            isDisabled={isSubmitting}
            styles={fullField}
            value={uri}
            onChange={handleUriChange}
          />
          <TextField
            label={t('reader.dialog.add.nameLabel')}
            placeholder={t('reader.dialog.add.namePlaceholder')}
            isDisabled={isSubmitting}
            styles={fullField}
            value={displayName}
            onChange={handleNameChange}
          />
          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('reader.dialog.add.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={isSubmitting} onPress={onCancel}>
          {t('reader.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={isSubmitting}
          isDisabled={uri.trim().length === 0}
          onPress={() => void submit()}
        >
          {t('reader.dialog.add.submit')}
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
  const { t } = useReaderI18n();
  const [displayName, setDisplayName] = useState(feed.displayName);
  const [submitError, setSubmitError] = useState<unknown>(null);

  const submit = async () => {
    if (isSubmitting) {
      return;
    }
    setSubmitError(null);
    try {
      await onSubmitRename({ feed, displayName: displayName.trim() });
    } catch (error) {
      setSubmitError(error);
    }
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    void submit();
  };

  const errorMessage =
    submitError !== null
      ? formatReaderError(submitError, t, t('reader.dialog.rename.errorFallback'))
      : null;

  return (
    <Dialog size="S" isKeyboardDismissDisabled={isSubmitting}>
      <Heading slot="title">{t('reader.dialog.rename.title')}</Heading>
      <Content>
        <Form styles={fullField} onSubmit={handleSubmit}>
          <TextField
            label={t('reader.dialog.rename.nameLabel')}
            description={t('reader.dialog.rename.description')}
            autoFocus
            isDisabled={isSubmitting}
            styles={fullField}
            value={displayName}
            onChange={(value) => {
              setDisplayName(value);
              if (submitError !== null) {
                setSubmitError(null);
              }
            }}
          />
          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('reader.dialog.rename.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={isSubmitting} onPress={onCancel}>
          {t('reader.common.cancel')}
        </Button>
        <Button variant="accent" isPending={isSubmitting} onPress={() => void submit()}>
          {t('reader.common.save')}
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
  const { t } = useReaderI18n();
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
          title={t('reader.dialog.unsubscribe.title', {
            name: dialog.feed.displayName || dialog.feed.uri,
          })}
          cancelLabel={t('reader.common.cancel')}
          primaryActionLabel={t('reader.dialog.unsubscribe.confirm')}
          autoFocusButton="cancel"
          isPrimaryActionDisabled={isDeleting}
          onCancel={onDismiss}
          onPrimaryAction={() => {
            void onDeleteFeed(dialog.feed);
          }}
        >
          {t('reader.dialog.unsubscribe.body')}
        </AlertDialog>
      ) : null}
    </DialogContainer>
  );
}

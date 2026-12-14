import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  SearchField,
  TextArea,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useState } from 'react';
import type { EditAudioWorkInput } from '../api';
import { formatAudioError, useAudioI18n } from '../i18n';
import type {
  AudioAccountProviderInfo,
  AudioCatalogCandidate,
  AudioCatalogInfo,
  AudioScannerInfo,
  AudioWorkDetail,
} from '../types';

const colStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const rowStyle = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

interface ScanAudioDialogProps {
  readonly context: PluginMountContext;
  readonly scanners: readonly AudioScannerInfo[];
  readonly onSubmit: (scanner: string, rootPath: string, label: string) => Promise<void>;
  readonly onClose: () => void;
}

export function ScanAudioDialog({ context, scanners, onSubmit, onClose }: ScanAudioDialogProps) {
  const { t } = useAudioI18n();
  const [scanner, setScanner] = useState(scanners[0]?.id ?? 'discover');
  const [rootPath, setRootPath] = useState('');
  const [label, setLabel] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleBrowse = async () => {
    const picked = await context.browseDirectory(rootPath || undefined);
    if (picked) {
      setRootPath(picked);
    }
  };

  const handleSubmit = async () => {
    if (!rootPath.trim()) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit(scanner, rootPath.trim(), label.trim());
      onClose();
    } catch (err) {
      setError(formatAudioError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('audio.dialog.scanTitle')}</Heading>
      <Content>
        <div className={colStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <Picker
            label={t('audio.dialog.scanner')}
            selectedKey={scanner}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setScanner(key);
              }
            }}
          >
            {scanners.map((s) => (
              <PickerItem key={s.id} id={s.id}>
                {s.displayName}
              </PickerItem>
            ))}
          </Picker>
          <div className={rowStyle}>
            <div style={{ flex: 1 }}>
              <TextField
                label={t('audio.dialog.rootPath')}
                value={rootPath}
                onChange={setRootPath}
                isRequired
              />
            </div>
            <Button variant="secondary" onPress={() => void handleBrowse()}>
              {t('audio.action.browse')}
            </Button>
          </div>
          <TextField label={t('audio.dialog.label')} value={label} onChange={setLabel} />
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('audio.action.cancel')}
        </Button>
        <Button
          variant="accent"
          onPress={() => void handleSubmit()}
          isDisabled={busy || !rootPath.trim()}
        >
          {busy ? t('audio.dialog.scanning') : t('audio.dialog.scanSubmit')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface ConnectAudioAccountDialogProps {
  readonly providers: readonly AudioAccountProviderInfo[];
  readonly onSubmit: (providerId: string, secret: string) => Promise<void>;
  readonly onClose: () => void;
}

export function ConnectAudioAccountDialog({
  providers,
  onSubmit,
  onClose,
}: ConnectAudioAccountDialogProps) {
  const { t } = useAudioI18n();
  const [providerId, setProviderId] = useState(providers[0]?.id ?? '');
  const [secret, setSecret] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const selectedProvider = providers.find((item) => item.id === providerId) ?? providers[0];

  const handleConnect = async () => {
    if (!selectedProvider) {
      return;
    }
    if (selectedProvider.usesToken && !secret.trim()) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit(selectedProvider.id, secret.trim());
      onClose();
    } catch (err) {
      setError(formatAudioError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('audio.dialog.connectTitle')}</Heading>
      <Content>
        <div className={colStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <Picker
            label={t('audio.dialog.connectProvider')}
            selectedKey={selectedProvider?.id ?? ''}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setProviderId(key);
                setSecret('');
              }
            }}
          >
            {providers.map((item) => (
              <PickerItem key={item.id} id={item.id}>
                {item.displayName}
              </PickerItem>
            ))}
          </Picker>
          {selectedProvider?.signInPage ? (
            <a
              href={selectedProvider.signInPage}
              target="_blank"
              rel="noreferrer"
              style={{ fontSize: 13, color: 'var(--aud-accent)' }}
            >
              {t('audio.dialog.connectOpenSignIn')}
            </a>
          ) : null}
          {selectedProvider?.usesToken ? (
            <TextField
              label={selectedProvider.credentialLabel || t('audio.dialog.connectCredential')}
              type="password"
              value={secret}
              onChange={setSecret}
              isRequired
            />
          ) : null}
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('audio.action.cancel')}
        </Button>
        <Button
          variant="accent"
          onPress={() => void handleConnect()}
          isDisabled={busy || !selectedProvider || (selectedProvider.usesToken && !secret.trim())}
        >
          {busy ? t('audio.dialog.connecting') : t('audio.dialog.connectSubmit')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface EditAudioWorkDialogProps {
  readonly detail: AudioWorkDetail;
  readonly onSubmit: (input: EditAudioWorkInput) => Promise<void>;
  readonly onClose: () => void;
}

export function EditAudioWorkDialog({ detail, onSubmit, onClose }: EditAudioWorkDialogProps) {
  const { t } = useAudioI18n();
  const [title, setTitle] = useState(detail.summary.title);
  const [altTitle, setAltTitle] = useState(detail.summary.altTitle);
  const [category, setCategory] = useState(detail.summary.category);
  const [releaseCode, setReleaseCode] = useState(detail.summary.releaseCode);
  const [circle, setCircle] = useState(detail.summary.circle);
  const [composer, setComposer] = useState(detail.summary.composer);
  const [released, setReleased] = useState(detail.summary.released);
  const [actorsText, setActorsText] = useState(detail.summary.voiceActors.join(', '));
  const [tagsText, setTagsText] = useState(detail.summary.tags.join(', '));
  const [rating, setRating] = useState(String(detail.summary.rating));
  const [notes, setNotes] = useState(detail.notes);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSave = async () => {
    setBusy(true);
    setError(null);
    try {
      const splitList = (raw: string) =>
        raw
          .split(/[,，]/)
          .map((s) => s.trim())
          .filter(Boolean);
      await onSubmit({
        workId: detail.summary.id,
        title: title.trim() || detail.summary.title,
        altTitle: altTitle.trim(),
        category: category.trim(),
        releaseCode: releaseCode.trim(),
        circle: circle.trim(),
        composer: composer.trim(),
        released: released.trim(),
        updateVoiceActors: true,
        voiceActors: splitList(actorsText),
        updateTags: true,
        tags: splitList(tagsText),
        rating: Math.max(0, Math.min(5, Number.parseInt(rating, 10) || 0)),
        notes: notes.trim(),
      });
      onClose();
    } catch (err) {
      setError(formatAudioError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('audio.dialog.editTitle')}</Heading>
      <Content>
        <div className={colStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <TextField label={t('audio.dialog.workTitle')} value={title} onChange={setTitle} />
          <TextField label={t('audio.dialog.altTitle')} value={altTitle} onChange={setAltTitle} />
          <TextField
            label={t('audio.dialog.category')}
            placeholder={t('audio.dialog.categoryPlaceholder')}
            value={category}
            onChange={setCategory}
          />
          <TextField
            label={t('audio.dialog.releaseCode')}
            value={releaseCode}
            onChange={setReleaseCode}
          />
          <TextField label={t('audio.dialog.circle')} value={circle} onChange={setCircle} />
          <TextField label={t('audio.dialog.composer')} value={composer} onChange={setComposer} />
          <TextField label={t('audio.dialog.released')} value={released} onChange={setReleased} />
          <TextField
            label={t('audio.dialog.voiceActors')}
            value={actorsText}
            onChange={setActorsText}
          />
          <TextField label={t('audio.dialog.tags')} value={tagsText} onChange={setTagsText} />
          <Picker
            label={t('audio.dialog.rating')}
            selectedKey={rating}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setRating(key);
              }
            }}
          >
            {['0', '1', '2', '3', '4', '5'].map((v) => (
              <PickerItem key={v} id={v}>
                {v === '0' ? '0' : '★'.repeat(Number(v))}
              </PickerItem>
            ))}
          </Picker>
          <TextArea label={t('audio.dialog.notes')} value={notes} onChange={setNotes} />
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('audio.action.cancel')}
        </Button>
        <Button variant="accent" onPress={() => void handleSave()} isDisabled={busy}>
          {t('audio.action.save')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface CatalogMatchDialogProps {
  readonly catalogs: readonly AudioCatalogInfo[];
  readonly initialQuery: string;
  readonly onSearch: (providerId: string, query: string) => Promise<AudioCatalogCandidate[]>;
  readonly onLink: (providerId: string, externalId: string) => Promise<void>;
  readonly onClose: () => void;
}

export function CatalogMatchDialog({
  catalogs,
  initialQuery,
  onSearch,
  onLink,
  onClose,
}: CatalogMatchDialogProps) {
  const { t } = useAudioI18n();
  const defaultCatalog = catalogs.find((c) => c.available) ?? catalogs[0];
  const [provider, setProvider] = useState(defaultCatalog?.providerId ?? '');
  const [query, setQuery] = useState(initialQuery);
  const [results, setResults] = useState<AudioCatalogCandidate[]>([]);
  const [searched, setSearched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const runSearch = async () => {
    if (!query.trim() || !provider) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const items = await onSearch(provider, query.trim());
      setResults(items);
      setSearched(true);
    } catch (err) {
      setError(formatAudioError(err, t));
    } finally {
      setBusy(false);
    }
  };

  const handleLink = async (candidate: AudioCatalogCandidate) => {
    setBusy(true);
    setError(null);
    try {
      await onLink(candidate.providerId, candidate.externalId);
      onClose();
    } catch (err) {
      setError(formatAudioError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="L">
      <Heading slot="title">{t('audio.dialog.catalogTitle')}</Heading>
      <Content>
        <div className={colStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <div className={rowStyle}>
            <Picker
              label={t('audio.dialog.catalogProvider')}
              selectedKey={provider}
              onSelectionChange={(key) => {
                if (typeof key === 'string') {
                  setProvider(key);
                }
              }}
            >
              {catalogs.map((c) => (
                <PickerItem key={c.providerId} id={c.providerId}>
                  {c.displayName}
                </PickerItem>
              ))}
            </Picker>
            <div style={{ flex: 1 }}>
              <SearchField
                label={t('audio.dialog.catalogQuery')}
                value={query}
                onChange={setQuery}
                onSubmit={() => void runSearch()}
              />
            </div>
            <Button
              variant="accent"
              onPress={() => void runSearch()}
              isDisabled={busy || !query.trim() || !provider}
            >
              {t('audio.action.search')}
            </Button>
          </div>

          <div
            style={{
              display: 'flex',
              flexDirection: 'column',
              gap: 8,
              maxHeight: 320,
              overflowY: 'auto',
            }}
          >
            {results.map((item) => (
              <div
                key={`${item.providerId}:${item.externalId}`}
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  gap: 10,
                  padding: '8px 10px',
                  borderRadius: 8,
                  border: '1px solid var(--aud-border)',
                }}
              >
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontWeight: 600, fontSize: 13 }}>{item.title}</div>
                  {item.altTitle ? (
                    <div style={{ fontSize: 12, color: 'var(--aud-muted)' }}>{item.altTitle}</div>
                  ) : null}
                  <div style={{ fontSize: 11, color: 'var(--aud-muted)' }}>
                    {[
                      `${item.providerId} #${item.externalId}`,
                      item.releaseCode,
                      item.circle,
                      item.category,
                      item.released,
                    ]
                      .filter(Boolean)
                      .join(' · ')}
                  </div>
                </div>
                <Button size="S" variant="secondary" onPress={() => void handleLink(item)}>
                  {t('audio.action.link')}
                </Button>
              </div>
            ))}
            {searched && results.length === 0 ? (
              <div style={{ fontSize: 13, color: 'var(--aud-muted)', padding: 12 }}>
                {t('audio.dialog.catalogEmpty')}
              </div>
            ) : null}
          </div>
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          {t('audio.action.cancel')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface NewPlaylistDialogProps {
  readonly onSubmit: (name: string, description: string) => Promise<void>;
  readonly onClose: () => void;
}

export function NewPlaylistDialog({ onSubmit, onClose }: NewPlaylistDialogProps) {
  const { t } = useAudioI18n();
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [busy, setBusy] = useState(false);

  const handleCreate = async () => {
    if (!name.trim()) {
      return;
    }
    setBusy(true);
    try {
      await onSubmit(name.trim(), description.trim());
      onClose();
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="S">
      <Heading slot="title">{t('audio.dialog.playlistTitle')}</Heading>
      <Content>
        <div className={colStyle}>
          <TextField
            label={t('audio.dialog.playlistName')}
            value={name}
            onChange={setName}
            isRequired
          />
          <TextField
            label={t('audio.dialog.playlistDescription')}
            value={description}
            onChange={setDescription}
          />
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('audio.action.cancel')}
        </Button>
        <Button
          variant="accent"
          onPress={() => void handleCreate()}
          isDisabled={busy || !name.trim()}
        >
          {t('audio.action.save')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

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
  TextArea,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useState } from 'react';
import type { EditGalleryItemInput } from '../api';
import { formatGalleryError, useGalleryI18n } from '../i18n';
import type {
  GalleryAccountProviderInfo,
  GalleryCatalogHit,
  GalleryCatalogInfo,
  GalleryItemDetail,
  GalleryScannerInfo,
  GameChoiceOption,
} from '../types';

const formColumnStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const pathRowStyle = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

interface ScanFolderDialogProps {
  readonly context: PluginMountContext;
  readonly scanners: readonly GalleryScannerInfo[];
  readonly onSubmit: (scanner: string, rootPath: string, label: string) => Promise<void>;
  readonly onClose: () => void;
}

export function ScanFolderDialog({ context, scanners, onSubmit, onClose }: ScanFolderDialogProps) {
  const { t } = useGalleryI18n();
  const [scanner, setScanner] = useState(scanners[0]?.id ?? 'discover');
  const [rootPath, setRootPath] = useState('');
  const [label, setLabel] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const activeScanner = scanners.find((s) => s.id === scanner);

  const handleBrowse = async () => {
    const picked = await context.browseDirectory(rootPath || undefined);
    if (picked) {
      setRootPath(picked);
    }
  };

  const handleScan = async () => {
    if (!rootPath.trim()) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit(scanner, rootPath.trim(), label.trim());
      onClose();
    } catch (err) {
      setError(formatGalleryError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('gallery.dialog.scanTitle')}</Heading>
      <Content>
        <div className={formColumnStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <Picker
            label={t('gallery.dialog.scanner')}
            selectedKey={scanner}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setScanner(key);
              }
            }}
          >
            {scanners.map((item) => (
              <PickerItem key={item.id} id={item.id}>
                {item.displayName}
              </PickerItem>
            ))}
          </Picker>
          {activeScanner ? (
            <div style={{ fontSize: 12, color: 'var(--gal-muted)' }}>
              {activeScanner.description}
            </div>
          ) : null}
          <div className={pathRowStyle}>
            <div style={{ flex: 1 }}>
              <TextField
                label={t('gallery.dialog.rootPath')}
                value={rootPath}
                onChange={setRootPath}
                isRequired
              />
            </div>
            <Button variant="secondary" onPress={() => void handleBrowse()}>
              {t('gallery.action.browse')}
            </Button>
          </div>
          <TextField label={t('gallery.dialog.label')} value={label} onChange={setLabel} />
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('gallery.action.cancel')}
        </Button>
        <Button
          variant="accent"
          onPress={() => void handleScan()}
          isDisabled={busy || !rootPath.trim()}
        >
          {busy ? t('gallery.dialog.scanning') : t('gallery.dialog.scanSubmit')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface ConnectAccountDialogProps {
  readonly providers: readonly GalleryAccountProviderInfo[];
  readonly onSubmit: (provider: string, secret: string) => Promise<void>;
  readonly onClose: () => void;
}

export function ConnectAccountDialog({ providers, onSubmit, onClose }: ConnectAccountDialogProps) {
  const { t } = useGalleryI18n();
  const [providerId, setProviderId] = useState(providers[0]?.id ?? '');
  const [secret, setSecret] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const selected = providers.find((p) => p.id === providerId);

  const handleConnect = async () => {
    if (!providerId) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await onSubmit(providerId, secret.trim());
      onClose();
    } catch (err) {
      setError(formatGalleryError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('gallery.dialog.connectTitle')}</Heading>
      <Content>
        <div className={formColumnStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <Picker
            label={t('gallery.dialog.provider')}
            selectedKey={providerId}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setProviderId(key);
              }
            }}
          >
            {providers.map((p) => (
              <PickerItem key={p.id} id={p.id}>
                {p.displayName}
              </PickerItem>
            ))}
          </Picker>
          {selected?.signInPage ? (
            <a href={selected.signInPage} target="_blank" rel="noreferrer" style={{ fontSize: 12 }}>
              {selected.signInPage}
            </a>
          ) : null}
          {selected?.usesToken ? (
            <TextField
              label={selected.credentialLabel || t('gallery.dialog.credential')}
              value={secret}
              onChange={setSecret}
              type="password"
              isRequired
            />
          ) : null}
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('gallery.action.cancel')}
        </Button>
        <Button
          variant="accent"
          onPress={() => void handleConnect()}
          isDisabled={busy || !providerId || (Boolean(selected?.usesToken) && !secret.trim())}
        >
          {busy ? t('gallery.dialog.connecting') : t('gallery.dialog.connectSubmit')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface MatchCatalogDialogProps {
  readonly detail: GalleryItemDetail;
  readonly catalogs: readonly GalleryCatalogInfo[];
  readonly onSearch: (provider: string, query: string) => Promise<GalleryCatalogHit[]>;
  readonly onLink: (provider: string, externalId: string) => Promise<void>;
  readonly onClose: () => void;
}

export function MatchCatalogDialog({
  detail,
  catalogs,
  onSearch,
  onLink,
  onClose,
}: MatchCatalogDialogProps) {
  const { t } = useGalleryI18n();
  const available = catalogs.filter((c) => c.available);
  const [provider, setProvider] = useState(available[0]?.id ?? catalogs[0]?.id ?? '');
  const [query, setQuery] = useState(
    detail.pages[0]?.md5 ? `md5:${detail.pages[0].md5}` : detail.summary.title,
  );
  const [hits, setHits] = useState<GalleryCatalogHit[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSearch = async () => {
    if (!provider || !query.trim()) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      setHits(await onSearch(provider, query.trim()));
    } catch (err) {
      setError(formatGalleryError(err, t));
    } finally {
      setBusy(false);
    }
  };

  const handleLink = async (hit: GalleryCatalogHit) => {
    setBusy(true);
    setError(null);
    try {
      await onLink(hit.provider, hit.externalId);
      onClose();
    } catch (err) {
      setError(formatGalleryError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="L">
      <Heading slot="title">{t('gallery.dialog.catalogTitle')}</Heading>
      <Content>
        <div className={formColumnStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <Picker
            label={t('gallery.dialog.catalogProvider')}
            selectedKey={provider}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setProvider(key);
              }
            }}
          >
            {catalogs.map((cat) => (
              <PickerItem key={cat.id} id={cat.id}>
                {cat.displayName}
              </PickerItem>
            ))}
          </Picker>
          <div className={pathRowStyle}>
            <div style={{ flex: 1 }}>
              <TextField
                label={t('gallery.dialog.catalogQuery')}
                value={query}
                onChange={setQuery}
              />
            </div>
            <Button variant="accent" onPress={() => void handleSearch()} isDisabled={busy}>
              {t('gallery.action.search')}
            </Button>
          </div>
          <div
            style={{
              display: 'flex',
              flexDirection: 'column',
              gap: 8,
              maxHeight: 280,
              overflowY: 'auto',
            }}
          >
            {hits.map((hit) => (
              <div
                key={`${hit.provider}:${hit.externalId}`}
                className="gal-origin-card"
                style={{ padding: '8px 10px' }}
              >
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontWeight: 600, fontSize: 13 }}>{hit.title}</div>
                  <div style={{ fontSize: 11, color: 'var(--gal-muted)' }}>
                    {[hit.creator, `#${hit.externalId}`, hit.tags.slice(0, 4).join(', ')]
                      .filter(Boolean)
                      .join(' · ')}
                  </div>
                </div>
                <Button
                  variant="secondary"
                  size="S"
                  onPress={() => void handleLink(hit)}
                  isDisabled={busy}
                >
                  {t('gallery.action.link')}
                </Button>
              </div>
            ))}
          </div>
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('gallery.action.cancel')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface EditGalleryItemDialogProps {
  readonly detail: GalleryItemDetail;
  readonly gameChoices: readonly GameChoiceOption[];
  readonly onSubmit: (input: EditGalleryItemInput) => Promise<void>;
  readonly onClose: () => void;
}

export function EditGalleryItemDialog({
  detail,
  gameChoices,
  onSubmit,
  onClose,
}: EditGalleryItemDialogProps) {
  const { t } = useGalleryI18n();
  const [title, setTitle] = useState(detail.summary.title);
  const [category, setCategory] = useState(detail.summary.category || 'Artwork');
  const [creator, setCreator] = useState(detail.summary.creator);
  const [sourceUri, setSourceUri] = useState(detail.summary.sourceUri);
  const [gameId, setGameId] = useState(detail.summary.gameId || '__none__');
  const [tagsText, setTagsText] = useState(detail.summary.tags.join(', '));
  const [rating, setRating] = useState(String(detail.summary.rating));
  const [notes, setNotes] = useState(detail.notes);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSave = async () => {
    setBusy(true);
    setError(null);
    try {
      const parsedRating = Math.max(0, Math.min(5, Number.parseInt(rating, 10) || 0));
      const matchedGame = gameChoices.find((g) => g.id === gameId);
      const parsedTags = tagsText
        .split(/[,，]/)
        .map((tag) => tag.trim())
        .filter(Boolean);

      await onSubmit({
        itemId: detail.summary.id,
        title: title.trim() || detail.summary.title,
        category: category.trim() || 'Artwork',
        creator: creator.trim(),
        sourceUri: sourceUri.trim(),
        updateGameLink: true,
        gameId: gameId === '__none__' ? '' : gameId,
        gameTitle: gameId === '__none__' ? '' : (matchedGame?.title ?? detail.summary.gameTitle),
        updateTags: true,
        tags: parsedTags,
        updateRating: true,
        rating: parsedRating,
        updateNotes: true,
        notes: notes.trim(),
      });
      onClose();
    } catch (err) {
      setError(formatGalleryError(err, t));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('gallery.dialog.editTitle')}</Heading>
      <Content>
        <div className={formColumnStyle}>
          {error ? (
            <InlineAlert variant="negative">
              <Heading>{error}</Heading>
            </InlineAlert>
          ) : null}
          <TextField label={t('gallery.dialog.itemTitle')} value={title} onChange={setTitle} />
          <TextField
            label={t('gallery.dialog.itemCategory')}
            value={category}
            onChange={setCategory}
          />
          <TextField label={t('gallery.dialog.creator')} value={creator} onChange={setCreator} />
          <TextField
            label={t('gallery.dialog.sourceUri')}
            value={sourceUri}
            onChange={setSourceUri}
          />
          {gameChoices.length > 0 ? (
            <Picker
              label={t('gallery.dialog.linkedGame')}
              selectedKey={gameId}
              onSelectionChange={(key) => {
                if (typeof key === 'string') {
                  setGameId(key);
                }
              }}
            >
              <PickerItem id="__none__">{t('gallery.dialog.noLinkedGame')}</PickerItem>
              {gameChoices.map((game) => (
                <PickerItem key={game.id} id={game.id}>
                  {game.title}
                </PickerItem>
              ))}
            </Picker>
          ) : null}
          <TextField label={t('gallery.dialog.tags')} value={tagsText} onChange={setTagsText} />
          <Picker
            label={t('gallery.dialog.rating')}
            selectedKey={rating}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setRating(key);
              }
            }}
          >
            {['0', '1', '2', '3', '4', '5'].map((val) => (
              <PickerItem key={val} id={val}>
                {val === '0' ? '0' : '★'.repeat(Number(val))}
              </PickerItem>
            ))}
          </Picker>
          <TextArea label={t('gallery.dialog.notes')} value={notes} onChange={setNotes} />
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('gallery.action.cancel')}
        </Button>
        <Button variant="accent" onPress={() => void handleSave()} isDisabled={busy}>
          {t('gallery.action.save')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface GroupItemsDialogProps {
  readonly count: number;
  readonly defaultTitle: string;
  readonly onSubmit: (title: string) => Promise<void>;
  readonly onClose: () => void;
}

export function GroupItemsDialog({
  count,
  defaultTitle,
  onSubmit,
  onClose,
}: GroupItemsDialogProps) {
  const { t } = useGalleryI18n();
  const [title, setTitle] = useState(defaultTitle);
  const [busy, setBusy] = useState(false);

  const handleConfirm = async () => {
    setBusy(true);
    try {
      await onSubmit(title.trim());
      onClose();
    } finally {
      setBusy(false);
    }
  };

  return (
    <Dialog size="S">
      <Heading slot="title">{t('gallery.dialog.groupTitle')}</Heading>
      <Content>
        <TextField label={t('gallery.dialog.groupHeading')} value={title} onChange={setTitle} />
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={busy}>
          {t('gallery.action.cancel')}
        </Button>
        <Button variant="accent" onPress={() => void handleConfirm()} isDisabled={busy}>
          {t('gallery.dialog.groupSubmit', { count })}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

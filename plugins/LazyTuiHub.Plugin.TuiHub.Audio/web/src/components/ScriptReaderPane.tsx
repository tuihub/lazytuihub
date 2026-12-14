import type { PluginMediaSnapshot } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Picker,
  PickerItem,
  SegmentedControl,
  SegmentedControlItem,
  Text,
} from '@react-spectrum/s2';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useRef, useState } from 'react';
import { formatTimeClock } from '../api';
import { useAudioI18n } from '../i18n';
import type { AudioWorkDetail, InspectedScript } from '../types';

type ReaderTab = 'script' | 'booklets' | 'details';

interface ScriptReaderPaneProps {
  readonly detail: AudioWorkDetail | null;
  readonly mediaSnapshot: PluginMediaSnapshot;
  readonly onInspectScript: (attachmentId: string) => Promise<InspectedScript>;
  readonly onSeek: (positionSec: number) => void;
  readonly onUnlinkCatalog: (providerId: string, externalId: string) => void;
}

export function ScriptReaderPane({
  detail,
  mediaSnapshot,
  onInspectScript,
  onSeek,
  onUnlinkCatalog,
}: ScriptReaderPaneProps) {
  const { t } = useAudioI18n();
  const [tab, setTab] = useState<ReaderTab>('script');
  const [selectedScriptId, setSelectedScriptId] = useState<string>('');
  const activeCueRef = useRef<HTMLButtonElement | null>(null);

  const scriptAttachments = useMemo(
    () => (detail?.attachments ?? []).filter((a) => a.kind === 'script'),
    [detail?.attachments],
  );
  const bookletAttachments = useMemo(
    () => (detail?.attachments ?? []).filter((a) => a.kind !== 'script'),
    [detail?.attachments],
  );

  const playingTrackId = mediaSnapshot.currentTrack?.id ?? null;
  const matchedTrackScriptId = useMemo(() => {
    if (!detail || !playingTrackId) {
      return null;
    }
    const track = detail.tracks.find((item) => item.id === playingTrackId);
    return track?.scriptAttachmentId || null;
  }, [detail, playingTrackId]);

  const effectiveScriptId =
    (selectedScriptId && scriptAttachments.some((s) => s.id === selectedScriptId)
      ? selectedScriptId
      : null) ??
    matchedTrackScriptId ??
    scriptAttachments[0]?.id ??
    '';

  const scriptQuery = useQuery({
    queryKey: ['audio-script', effectiveScriptId],
    enabled: tab === 'script' && Boolean(effectiveScriptId),
    queryFn: () => onInspectScript(effectiveScriptId),
  });

  const cues = scriptQuery.data?.cues ?? [];
  const isTrackInThisWork = Boolean(
    detail && playingTrackId && detail.tracks.some((item) => item.id === playingTrackId),
  );

  const activeCueIndex = useMemo(() => {
    if (!scriptQuery.data?.timed || !isTrackInThisWork) {
      return -1;
    }
    const now = mediaSnapshot.currentTimeSec;
    let found = -1;
    for (let i = 0; i < cues.length; i += 1) {
      if (now >= cues[i].cueStartSec) {
        found = i;
      } else {
        break;
      }
    }
    return found;
  }, [cues, isTrackInThisWork, mediaSnapshot.currentTimeSec, scriptQuery.data?.timed]);

  useEffect(() => {
    if (activeCueIndex >= 0 && activeCueRef.current) {
      activeCueRef.current.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    }
  }, [activeCueIndex]);

  if (!detail) {
    return (
      <aside className="aud-reader">
        <div className="aud-empty">{t('audio.panel.noWork')}</div>
      </aside>
    );
  }

  return (
    <aside className="aud-reader">
      <SegmentedControl
        selectedKey={tab}
        onSelectionChange={(key) => {
          if (typeof key === 'string') {
            setTab(key as ReaderTab);
          }
        }}
      >
        <SegmentedControlItem id="script">{t('audio.panel.script')}</SegmentedControlItem>
        <SegmentedControlItem id="booklets">{t('audio.panel.booklets')}</SegmentedControlItem>
        <SegmentedControlItem id="details">{t('audio.panel.details')}</SegmentedControlItem>
      </SegmentedControl>

      {tab === 'script' ? (
        scriptAttachments.length === 0 ? (
          <div className="aud-empty">{t('audio.panel.noScript')}</div>
        ) : (
          <>
            {scriptAttachments.length > 1 ? (
              <Picker
                aria-label={t('audio.panel.script')}
                selectedKey={effectiveScriptId}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setSelectedScriptId(key);
                  }
                }}
              >
                {scriptAttachments.map((att) => (
                  <PickerItem key={att.id} id={att.id}>
                    {att.title}
                  </PickerItem>
                ))}
              </Picker>
            ) : (
              <div style={{ fontSize: 12, color: 'var(--aud-muted)' }}>
                {scriptAttachments[0]?.title}
                {scriptQuery.data?.timed ? ` · ${t('audio.panel.clickToSeek')}` : ''}
              </div>
            )}

            <div className="aud-cue-list">
              {cues.map((cue, idx) => {
                const isActive = idx === activeCueIndex;
                return (
                  <button
                    key={`${cue.cueStartSec}-${cue.cueEndSec ?? 'end'}-${cue.text}`}
                    ref={isActive ? activeCueRef : undefined}
                    type="button"
                    className="aud-cue-line"
                    data-active={isActive}
                    onClick={() => {
                      if (scriptQuery.data?.timed && isTrackInThisWork) {
                        onSeek(cue.cueStartSec);
                      }
                    }}
                  >
                    {scriptQuery.data?.timed ? (
                      <span className="aud-cue-time">{formatTimeClock(cue.cueStartSec)}</span>
                    ) : null}
                    <span>{cue.text}</span>
                  </button>
                );
              })}
            </div>
          </>
        )
      ) : null}

      {tab === 'booklets' ? (
        bookletAttachments.length === 0 ? (
          <div className="aud-empty">{t('audio.panel.noBooklets')}</div>
        ) : (
          <div className="aud-cue-list" style={{ gap: 10 }}>
            {bookletAttachments.map((att) => (
              <div
                key={att.id}
                style={{
                  border: '1px solid var(--aud-border)',
                  borderRadius: 8,
                  padding: 8,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 6,
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12 }}>
                  <strong style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>
                    {att.title}
                  </strong>
                  <Badge variant="neutral">{att.format.toUpperCase()}</Badge>
                </div>
                {att.kind === 'image' || att.kind === 'cover' ? (
                  <img
                    src={att.fileUri}
                    alt={att.title}
                    style={{ width: '100%', borderRadius: 6, maxHeight: 200, objectFit: 'cover' }}
                  />
                ) : (
                  <a href={att.fileUri} target="_blank" rel="noreferrer" style={{ fontSize: 12 }}>
                    {att.title}
                  </a>
                )}
              </div>
            ))}
          </div>
        )
      ) : null}

      {tab === 'details' ? (
        <div className="aud-cue-list" style={{ gap: 10, fontSize: 12 }}>
          {detail.summary.gameTitle ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.linkedGame')}
              </div>
              <div>{detail.summary.gameTitle}</div>
            </div>
          ) : null}
          {detail.summary.releaseCode ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.releaseCode')}
              </div>
              <div className="aud-mono">{detail.summary.releaseCode}</div>
            </div>
          ) : null}
          {detail.summary.circle ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.circle')}
              </div>
              <div>{detail.summary.circle}</div>
            </div>
          ) : null}
          {detail.summary.composer ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.composer')}
              </div>
              <div>{detail.summary.composer}</div>
            </div>
          ) : null}
          {detail.summary.released ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.released')}
              </div>
              <div>{detail.summary.released}</div>
            </div>
          ) : null}
          {detail.summary.voiceActors.length > 0 ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.cast')}
              </div>
              <div className="aud-chip-wrap" style={{ padding: 0 }}>
                {detail.summary.voiceActors.map((actor) => (
                  <span key={actor} className="aud-chip">
                    {actor}
                  </span>
                ))}
              </div>
            </div>
          ) : null}
          {detail.summary.tags.length > 0 ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.tags')}
              </div>
              <div className="aud-chip-wrap" style={{ padding: 0 }}>
                {detail.summary.tags.map((tag) => (
                  <span key={tag} className="aud-chip">
                    {tag}
                  </span>
                ))}
              </div>
            </div>
          ) : null}
          {detail.notes ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.notes')}
              </div>
              <p style={{ margin: 0, whiteSpace: 'pre-wrap' }}>{detail.notes}</p>
            </div>
          ) : null}
          {detail.rootPath ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.path')}
              </div>
              <div className="aud-mono" style={{ color: 'var(--aud-muted)' }}>
                {detail.rootPath}
              </div>
            </div>
          ) : null}
          {detail.catalogLinks.length > 0 ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.catalogLinks')}
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                {detail.catalogLinks.map((link) => (
                  <div
                    key={`${link.providerId}:${link.externalId}`}
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: 8,
                      padding: '6px 8px',
                      borderRadius: 6,
                      background: 'var(--aud-surface-alt)',
                    }}
                  >
                    <a href={link.sourceUri} target="_blank" rel="noreferrer">
                      {`${link.providerId} #${link.externalId}: ${link.title}`}
                    </a>
                    {detail.canEdit ? (
                      <ActionButton
                        isQuiet
                        size="S"
                        onPress={() => onUnlinkCatalog(link.providerId, link.externalId)}
                      >
                        <Text>{t('audio.action.unlink')}</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                ))}
              </div>
            </div>
          ) : null}
          {detail.observations.length > 0 ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.observations')}
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                {detail.observations.map((obs) => (
                  <div
                    key={`${obs.connectionId}:${obs.provider}:${obs.externalId}:${obs.rootPath}`}
                    style={{
                      display: 'flex',
                      flexDirection: 'column',
                      gap: 3,
                      padding: '6px 8px',
                      borderRadius: 6,
                      background: 'var(--aud-surface-alt)',
                    }}
                  >
                    <div
                      style={{
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        gap: 6,
                      }}
                    >
                      <strong style={{ fontSize: 12 }}>
                        {obs.label || obs.provider || obs.connectionId}
                      </strong>
                      <Badge variant={obs.local ? 'neutral' : 'informative'}>
                        {obs.local ? t('audio.badge.local') : obs.status || t('audio.badge.online')}
                      </Badge>
                    </div>
                    {obs.provider || obs.externalId ? (
                      <div className="aud-mono" style={{ color: 'var(--aud-muted)' }}>
                        {[obs.provider, obs.externalId].filter(Boolean).join(': ')}
                      </div>
                    ) : null}
                  </div>
                ))}
              </div>
            </div>
          ) : null}
          {detail.overriddenFields.length > 0 ? (
            <div>
              <div className="aud-section-title" style={{ paddingLeft: 0 }}>
                {t('audio.panel.overrides')}
              </div>
              <div className="aud-chip-wrap" style={{ padding: 0 }}>
                {detail.overriddenFields.map((field) => (
                  <span key={field} className="aud-chip">
                    {field}
                  </span>
                ))}
              </div>
            </div>
          ) : null}
        </div>
      ) : null}
    </aside>
  );
}

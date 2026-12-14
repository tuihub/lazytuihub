import { ActionButton, Text, ToggleButton } from '@react-spectrum/s2';
import AudioWave from '@react-spectrum/s2/icons/AudioWave';
import Clock from '@react-spectrum/s2/icons/Clock';
import Close from '@react-spectrum/s2/icons/Close';
import Pause from '@react-spectrum/s2/icons/Pause';
import Play from '@react-spectrum/s2/icons/Play';
import StepBackward from '@react-spectrum/s2/icons/StepBackward';
import StepForward from '@react-spectrum/s2/icons/StepForward';
import VolumeOff from '@react-spectrum/s2/icons/VolumeOff';
import VolumeTwo from '@react-spectrum/s2/icons/VolumeTwo';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useSyncExternalStore } from 'react';
import type { PluginMediaSleepTimer } from '../../../../../.agents/web/plugin-contract';
import { useHostI18n } from '../i18n';
import { hostMediaPlayer } from '../services/mediaPlayer';
import { appRouter } from '../services/router';

const RATES = [1, 1.25, 1.5, 2] as const;
const SLEEP_MODES: readonly PluginMediaSleepTimer[] = ['off', '15m', '30m', 'track'];

const barStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
  paddingX: 16,
  paddingY: 8,
  backgroundColor: 'layer-2',
  borderTopWidth: 1,
  borderTopColor: 'gray-300',
  borderTopStyle: 'solid',
  flexShrink: 0,
  minHeight: 56,
  boxSizing: 'border-box',
});

const trackMetaStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  minWidth: 0,
  width: '[240px]',
  flexShrink: 1,
});

const coverBoxStyle = style({
  width: 40,
  height: 40,
  borderRadius: 'default',
  overflow: 'hidden',
  backgroundColor: 'gray-200',
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'center',
  flexShrink: 0,
});

const coverImgStyle = style({
  width: 'full',
  height: 'full',
  objectFit: 'cover',
});

const titleColumnStyle = style({
  display: 'flex',
  flexDirection: 'column',
  minWidth: 0,
  overflow: 'hidden',
});

const trackButtonStyle = style({
  backgroundColor: 'transparent',
  borderWidth: 0,
  padding: 0,
  textAlign: 'start',
  cursor: 'pointer',
  color: 'heading',
  fontWeight: 'medium',
  fontSize: 'body-sm',
  whiteSpace: 'nowrap',
  overflow: 'hidden',
  textOverflow: 'ellipsis',
});

const subtitleStyle = style({
  color: 'neutral-subdued',
  fontSize: 'detail',
  whiteSpace: 'nowrap',
  overflow: 'hidden',
  textOverflow: 'ellipsis',
});

const controlsStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 4,
  flexShrink: 0,
});

const scrubGroupStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexGrow: 1,
  minWidth: '[140px]',
});

const timeStyle = style({
  fontSize: 'detail',
  color: 'neutral-subdued',
  fontVariantNumeric: 'tabular-nums',
  whiteSpace: 'nowrap',
});

const rightToolsStyle = style({
  display: 'flex',
  alignItems: 'center',
  gap: 4,
  flexShrink: 0,
});

function formatDuration(seconds: number): string {
  const safe = Number.isFinite(seconds) && seconds > 0 ? Math.floor(seconds) : 0;
  const hrs = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = safe % 60;
  if (hrs > 0) {
    return `${hrs}:${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  }
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

export function GlobalMediaBar() {
  const { t } = useHostI18n();
  const snapshot = useSyncExternalStore(
    (listener) => hostMediaPlayer.subscribe(listener),
    () => hostMediaPlayer.getSnapshot(),
  );

  const track = snapshot.currentTrack;
  if (!track) {
    return null;
  }

  const nextRate = () => {
    const idx = RATES.indexOf(snapshot.playbackRate as (typeof RATES)[number]);
    const next = RATES[(idx + 1) % RATES.length];
    hostMediaPlayer.setPlaybackRate(next);
  };

  const nextSleepTimer = () => {
    const idx = SLEEP_MODES.indexOf(snapshot.sleepTimer);
    hostMediaPlayer.setSleepTimer(SLEEP_MODES[(idx + 1) % SLEEP_MODES.length]);
  };

  const sleepLabel =
    snapshot.sleepTimer === 'off'
      ? ''
      : snapshot.sleepTimer === 'track'
        ? t('media.sleepTrack')
        : snapshot.sleepTimer;

  return (
    <section className={barStyle} aria-label={t('media.playerAria')}>
      <div className={trackMetaStyle}>
        <div className={coverBoxStyle}>
          {track.coverUrl ? (
            <img className={coverImgStyle} src={track.coverUrl} alt="" />
          ) : (
            <AudioWave />
          )}
        </div>
        <div className={titleColumnStyle}>
          <button
            type="button"
            className={trackButtonStyle}
            title={track.title}
            onClick={() => {
              if (track.targetHref) {
                appRouter.navigate(track.targetHref);
              }
            }}
          >
            {track.title}
          </button>
          {track.subtitle ? (
            <span className={subtitleStyle} title={track.subtitle}>
              {track.subtitle}
            </span>
          ) : null}
        </div>
      </div>

      <div className={controlsStyle}>
        <ActionButton
          isQuiet
          size="S"
          aria-label={t('media.previous')}
          onPress={() => hostMediaPlayer.previous()}
        >
          <StepBackward />
        </ActionButton>
        <ActionButton
          size="S"
          aria-label={snapshot.playing ? t('media.pause') : t('media.play')}
          onPress={() => hostMediaPlayer.togglePlay()}
        >
          {snapshot.playing ? <Pause /> : <Play />}
        </ActionButton>
        <ActionButton
          isQuiet
          size="S"
          aria-label={t('media.next')}
          onPress={() => hostMediaPlayer.next()}
        >
          <StepForward />
        </ActionButton>
      </div>

      <div className={scrubGroupStyle}>
        <span className={timeStyle}>{formatDuration(snapshot.currentTimeSec)}</span>
        <input
          type="range"
          min={0}
          max={snapshot.durationSec > 0 ? snapshot.durationSec : 1}
          step={0.5}
          value={Math.min(
            snapshot.currentTimeSec,
            snapshot.durationSec > 0 ? snapshot.durationSec : 1,
          )}
          aria-label={t('media.seek')}
          style={{ flex: 1, accentColor: 'var(--spectrum-accent-color-900, #3b63fb)' }}
          onChange={(event) => hostMediaPlayer.seek(Number(event.target.value))}
        />
        <span className={timeStyle}>{formatDuration(snapshot.durationSec)}</span>
      </div>

      <div className={rightToolsStyle}>
        <ActionButton isQuiet size="S" aria-label={t('media.playbackRate')} onPress={nextRate}>
          <Text>{`${snapshot.playbackRate}x`}</Text>
        </ActionButton>
        <ToggleButton
          isQuiet
          size="S"
          isSelected={snapshot.sleepTimer !== 'off'}
          aria-label={t('media.sleepTimer')}
          onChange={nextSleepTimer}
        >
          <Clock />
          {sleepLabel ? <Text>{sleepLabel}</Text> : null}
        </ToggleButton>
        <ActionButton
          isQuiet
          size="S"
          aria-label={snapshot.muted ? t('media.unmute') : t('media.mute')}
          onPress={() => hostMediaPlayer.setMuted(!snapshot.muted)}
        >
          {snapshot.muted || snapshot.volume === 0 ? <VolumeOff /> : <VolumeTwo />}
        </ActionButton>
        <input
          type="range"
          min={0}
          max={1}
          step={0.05}
          value={snapshot.muted ? 0 : snapshot.volume}
          aria-label={t('media.volume')}
          style={{ width: 68, accentColor: 'var(--spectrum-accent-color-900, #3b63fb)' }}
          onChange={(event) => hostMediaPlayer.setVolume(Number(event.target.value))}
        />
        <ActionButton
          isQuiet
          size="S"
          aria-label={t('media.close')}
          onPress={() => hostMediaPlayer.clear()}
        >
          <Close />
        </ActionButton>
      </div>
    </section>
  );
}

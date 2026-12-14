import type {
  PluginMediaController,
  PluginMediaSleepTimer,
  PluginMediaSnapshot,
  PluginMediaTrack,
} from '../../../../../.agents/web/plugin-contract';

const PROGRESS_REPORT_INTERVAL_MS = 5000;
const CUE_CONTIGUOUS_TOLERANCE_SEC = 0.4;

const EMPTY_SNAPSHOT: PluginMediaSnapshot = {
  ownerPluginId: null,
  queue: [],
  currentIndex: -1,
  currentTrack: null,
  playing: false,
  currentTimeSec: 0,
  durationSec: 0,
  volume: 1,
  muted: false,
  playbackRate: 1,
  sleepTimer: 'off',
};

class HostMediaPlayer {
  private readonly audio: HTMLAudioElement;
  private readonly listeners = new Set<() => void>();
  private snapshot: PluginMediaSnapshot = EMPTY_SNAPSHOT;
  private pendingSeekSec: number | null = null;
  private lastProgressReportAt = 0;
  private sleepDeadlineMs: number | null = null;

  constructor() {
    this.audio = new Audio();
    this.audio.preload = 'metadata';

    this.audio.addEventListener('loadedmetadata', () => {
      if (this.pendingSeekSec !== null) {
        const target = this.pendingSeekSec;
        this.pendingSeekSec = null;
        this.applyRawSeek(target);
      }
      this.syncTimes();
    });

    this.audio.addEventListener('timeupdate', () => {
      this.handleTimeUpdate();
    });

    this.audio.addEventListener('play', () => {
      this.updateSnapshot({ playing: true });
      this.syncMediaSession();
    });

    this.audio.addEventListener('pause', () => {
      this.reportProgressNow(false);
      this.updateSnapshot({ playing: false });
      this.syncMediaSession();
    });

    this.audio.addEventListener('ended', () => {
      this.handleTrackCompleted();
    });

    this.audio.addEventListener('durationchange', () => {
      this.syncTimes();
    });

    this.audio.addEventListener('volumechange', () => {
      this.updateSnapshot({
        volume: this.audio.volume,
        muted: this.audio.muted,
      });
    });

    this.audio.addEventListener('ratechange', () => {
      this.updateSnapshot({ playbackRate: this.audio.playbackRate });
    });

    this.registerMediaSessionHandlers();
  }

  getSnapshot(): PluginMediaSnapshot {
    return this.snapshot;
  }

  subscribe(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  }

  createPluginController(pluginId: string): PluginMediaController {
    return {
      state: {
        get: () => this.getSnapshot(),
        subscribe: (listener) => this.subscribe(listener),
      },
      playQueue: (tracks, startIndex = 0) => this.playQueue(pluginId, tracks, startIndex),
      togglePlay: () => this.togglePlay(),
      pause: () => this.pause(),
      seek: (positionSec) => this.seek(positionSec),
      next: () => this.next(),
      previous: () => this.previous(),
      setVolume: (volume) => this.setVolume(volume),
      setMuted: (muted) => this.setMuted(muted),
      setPlaybackRate: (rate) => this.setPlaybackRate(rate),
      setSleepTimer: (mode) => this.setSleepTimer(mode),
      clear: () => this.clear(),
    };
  }

  playQueue(ownerPluginId: string, tracks: readonly PluginMediaTrack[], startIndex = 0): void {
    if (tracks.length === 0) {
      this.clear();
      return;
    }
    const clampedIndex = Math.max(0, Math.min(tracks.length - 1, startIndex));
    this.reportProgressNow(false);
    const nextTrack = tracks[clampedIndex];
    const previousTrack = this.snapshot.currentTrack;
    this.updateSnapshot({
      ownerPluginId,
      queue: [...tracks],
      currentIndex: clampedIndex,
      currentTrack: nextTrack,
      currentTimeSec: Math.max(0, nextTrack.initialPositionSec ?? 0),
      durationSec: this.computeTrackDuration(nextTrack),
    });
    this.loadAndPlay(nextTrack, previousTrack, true);
  }

  togglePlay(): void {
    if (!this.snapshot.currentTrack) {
      return;
    }
    if (this.audio.paused) {
      void this.audio.play().catch(() => {});
    } else {
      this.audio.pause();
    }
  }

  pause(): void {
    this.audio.pause();
  }

  seek(positionSec: number): void {
    const track = this.snapshot.currentTrack;
    if (!track) {
      return;
    }
    const start = track.startSec ?? 0;
    const duration = this.computeTrackDuration(track);
    const clamped = Math.max(0, duration > 0 ? Math.min(duration, positionSec) : positionSec);
    const rawTarget = start + clamped;
    if (this.audio.readyState >= 1) {
      this.applyRawSeek(rawTarget);
      this.updateSnapshot({ currentTimeSec: clamped });
    } else {
      this.pendingSeekSec = rawTarget;
      this.updateSnapshot({ currentTimeSec: clamped });
    }
  }

  next(): void {
    if (this.snapshot.queue.length === 0) {
      return;
    }
    const nextIndex = this.snapshot.currentIndex + 1;
    if (nextIndex >= this.snapshot.queue.length) {
      this.pause();
      return;
    }
    this.switchToIndex(nextIndex, false);
  }

  previous(): void {
    if (this.snapshot.queue.length === 0) {
      return;
    }
    if (this.snapshot.currentTimeSec > 3 || this.snapshot.currentIndex <= 0) {
      this.seek(0);
      return;
    }
    this.switchToIndex(this.snapshot.currentIndex - 1, false);
  }

  setVolume(volume: number): void {
    const clamped = Math.max(0, Math.min(1, volume));
    this.audio.volume = clamped;
    if (clamped > 0 && this.audio.muted) {
      this.audio.muted = false;
    }
  }

  setMuted(muted: boolean): void {
    this.audio.muted = muted;
  }

  setPlaybackRate(rate: number): void {
    const clamped = Math.max(0.5, Math.min(3, rate));
    this.audio.playbackRate = clamped;
    this.updateSnapshot({ playbackRate: clamped });
  }

  setSleepTimer(mode: PluginMediaSleepTimer): void {
    if (mode === '15m') {
      this.sleepDeadlineMs = Date.now() + 15 * 60 * 1000;
    } else if (mode === '30m') {
      this.sleepDeadlineMs = Date.now() + 30 * 60 * 1000;
    } else {
      this.sleepDeadlineMs = null;
    }
    this.updateSnapshot({ sleepTimer: mode });
  }

  clear(): void {
    this.reportProgressNow(false);
    this.audio.pause();
    this.audio.removeAttribute('src');
    this.audio.load();
    this.pendingSeekSec = null;
    this.sleepDeadlineMs = null;
    this.snapshot = {
      ...EMPTY_SNAPSHOT,
      volume: this.audio.volume,
      muted: this.audio.muted,
      playbackRate: this.audio.playbackRate,
    };
    this.emit();
  }

  private switchToIndex(nextIndex: number, fromAutoComplete: boolean): void {
    const previousTrack = this.snapshot.currentTrack;
    const nextTrack = this.snapshot.queue[nextIndex];
    if (!nextTrack) {
      return;
    }
    if (!fromAutoComplete) {
      this.reportProgressNow(false);
    }
    this.updateSnapshot({
      currentIndex: nextIndex,
      currentTrack: nextTrack,
      currentTimeSec: Math.max(0, nextTrack.initialPositionSec ?? 0),
      durationSec: this.computeTrackDuration(nextTrack),
    });
    this.loadAndPlay(nextTrack, previousTrack, !fromAutoComplete);
  }

  private loadAndPlay(
    nextTrack: PluginMediaTrack,
    previousTrack: PluginMediaTrack | null,
    forceSeek: boolean,
  ): void {
    const nextStart = nextTrack.startSec ?? 0;
    const initialPos = Math.max(0, nextTrack.initialPositionSec ?? 0);
    const rawTarget = nextStart + initialPos;
    const sameStream =
      previousTrack !== null &&
      previousTrack.streamUrl === nextTrack.streamUrl &&
      this.audio.src.length > 0;

    if (sameStream) {
      const gaplessContiguous =
        !forceSeek &&
        initialPos === 0 &&
        Math.abs(this.audio.currentTime - nextStart) <= CUE_CONTIGUOUS_TOLERANCE_SEC;
      if (!gaplessContiguous) {
        if (this.audio.readyState >= 1) {
          this.applyRawSeek(rawTarget);
        } else {
          this.pendingSeekSec = rawTarget;
        }
      }
    } else {
      this.pendingSeekSec = rawTarget > 0 ? rawTarget : null;
      this.audio.src = nextTrack.streamUrl;
      this.audio.load();
    }

    this.audio.playbackRate = this.snapshot.playbackRate;
    this.lastProgressReportAt = Date.now();
    this.syncMediaSession();
    void this.audio.play().catch(() => {});
  }

  private handleTimeUpdate(): void {
    const track = this.snapshot.currentTrack;
    if (!track) {
      return;
    }
    if (this.sleepDeadlineMs !== null && Date.now() >= this.sleepDeadlineMs) {
      this.sleepDeadlineMs = null;
      this.audio.pause();
      this.updateSnapshot({ sleepTimer: 'off' });
      return;
    }

    const start = track.startSec ?? 0;
    const end = track.endSec ?? null;
    if (end !== null && end > start && this.audio.currentTime >= end) {
      this.handleTrackCompleted();
      return;
    }

    this.syncTimes();

    const now = Date.now();
    if (!this.audio.paused && now - this.lastProgressReportAt >= PROGRESS_REPORT_INTERVAL_MS) {
      this.lastProgressReportAt = now;
      this.reportProgressNow(false);
    }
  }

  private handleTrackCompleted(): void {
    const track = this.snapshot.currentTrack;
    if (!track) {
      return;
    }
    const duration = this.computeTrackDuration(track);
    track.onReportProgress?.(duration, true);
    this.lastProgressReportAt = Date.now();

    if (this.snapshot.sleepTimer === 'track') {
      this.audio.pause();
      this.updateSnapshot({ sleepTimer: 'off', playing: false });
      return;
    }

    const nextIndex = this.snapshot.currentIndex + 1;
    if (nextIndex < this.snapshot.queue.length) {
      this.switchToIndex(nextIndex, true);
    } else {
      this.audio.pause();
      this.updateSnapshot({ playing: false, currentTimeSec: duration });
    }
  }

  private reportProgressNow(completed: boolean): void {
    const track = this.snapshot.currentTrack;
    if (!track?.onReportProgress) {
      return;
    }
    track.onReportProgress(this.snapshot.currentTimeSec, completed);
  }

  private syncTimes(): void {
    const track = this.snapshot.currentTrack;
    if (!track) {
      return;
    }
    const start = track.startSec ?? 0;
    const duration = this.computeTrackDuration(track);
    const current = Math.max(0, this.audio.currentTime - start);
    const clampedCurrent = duration > 0 ? Math.min(duration, current) : current;
    if (
      Math.abs(clampedCurrent - this.snapshot.currentTimeSec) >= 0.2 ||
      Math.abs(duration - this.snapshot.durationSec) >= 0.2
    ) {
      this.updateSnapshot({
        currentTimeSec: clampedCurrent,
        durationSec: duration,
      });
    }
  }

  private computeTrackDuration(track: PluginMediaTrack): number {
    const start = track.startSec ?? 0;
    const end = track.endSec ?? null;
    if (end !== null && end > start) {
      return end - start;
    }
    if (Number.isFinite(this.audio.duration) && this.audio.duration > start) {
      return this.audio.duration - start;
    }
    return 0;
  }

  private applyRawSeek(targetSec: number): void {
    try {
      this.audio.currentTime = Math.max(0, targetSec);
    } catch {
      // Ignore seek errors before stream metadata resolves.
    }
  }

  private syncMediaSession(): void {
    if (typeof navigator === 'undefined' || !('mediaSession' in navigator)) {
      return;
    }
    const track = this.snapshot.currentTrack;
    if (!track) {
      navigator.mediaSession.metadata = null;
      return;
    }
    try {
      navigator.mediaSession.metadata = new MediaMetadata({
        title: track.title,
        artist: track.subtitle ?? '',
        artwork: track.coverUrl ? [{ src: track.coverUrl }] : [],
      });
      navigator.mediaSession.playbackState = this.snapshot.playing ? 'playing' : 'paused';
    } catch {
      // Ignore unsupported browser MediaSession fields.
    }
  }

  private registerMediaSessionHandlers(): void {
    if (typeof navigator === 'undefined' || !('mediaSession' in navigator)) {
      return;
    }
    const handlers: Array<[MediaSessionAction, MediaSessionActionHandler]> = [
      ['play', () => this.togglePlay()],
      ['pause', () => this.pause()],
      ['previoustrack', () => this.previous()],
      ['nexttrack', () => this.next()],
    ];
    for (const [action, handler] of handlers) {
      try {
        navigator.mediaSession.setActionHandler(action, handler);
      } catch {
        // Ignore unsupported MediaSession actions.
      }
    }
  }

  private updateSnapshot(patch: Partial<PluginMediaSnapshot>): void {
    this.snapshot = { ...this.snapshot, ...patch };
    this.emit();
  }

  private emit(): void {
    for (const listener of this.listeners) {
      listener();
    }
  }
}

export const hostMediaPlayer = new HostMediaPlayer();

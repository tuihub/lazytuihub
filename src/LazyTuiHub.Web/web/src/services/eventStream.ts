import type { WebHostEvent } from '@lazytuihub/plugin-contract';
import { useShellStore } from '../state/shellStore';
import { buildAuthHeaders } from './apiClient';

type EventListener = (event: WebHostEvent) => void;

const RECONNECT_DELAYS_MS = [1000, 2000, 5000, 10000];

class WebEventStreamManager {
  private readonly listeners = new Set<EventListener>();
  private controller: AbortController | null = null;
  private reconnectTimer: number | null = null;
  private attempt = 0;
  private activeKey: string | null = null;

  subscribe(listener: EventListener): () => void {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  }

  subscribePlugin(pluginId: string, listener: EventListener): () => void {
    const filtered: EventListener = (event) => {
      if (event.pluginId === pluginId) {
        listener(event);
      }
    };
    return this.subscribe(filtered);
  }

  start(connectionKey: string): void {
    if (this.activeKey === connectionKey && this.controller) {
      return;
    }
    this.stop();
    this.activeKey = connectionKey;
    this.attempt = 0;
    this.connect();
  }

  stop(): void {
    this.activeKey = null;
    if (this.reconnectTimer !== null) {
      window.clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }
    if (this.controller) {
      this.controller.abort();
      this.controller = null;
    }
    useShellStore.getState().setSseStatus('disconnected');
  }

  private connect(): void {
    if (!this.activeKey) {
      return;
    }
    const controller = new AbortController();
    this.controller = controller;
    useShellStore.getState().setSseStatus('connecting');

    void this.runStream(controller);
  }

  private async runStream(controller: AbortController): Promise<void> {
    try {
      const response = await fetch('/api/web/events', {
        method: 'GET',
        headers: buildAuthHeaders({ Accept: 'text/event-stream' }),
        cache: 'no-store',
        signal: controller.signal,
      });

      if (response.status === 401) {
        this.stop();
        const { authToken } = useShellStore.getState();
        if (authToken) {
          useShellStore.getState().clearSession('Session expired while connected to event stream.');
        }
        return;
      }

      if (response.status === 403 || !response.ok || !response.body) {
        throw new Error(`Event stream rejected with status ${response.status}`);
      }

      this.attempt = 0;
      useShellStore.getState().setSseStatus('connected');

      const reader = response.body.getReader();
      const decoder = new TextDecoder();
      let buffer = '';

      while (!controller.signal.aborted) {
        const { value, done } = await reader.read();
        if (done) {
          break;
        }
        buffer += decoder.decode(value, { stream: true });
        buffer = this.consumeFrames(buffer);
      }

      if (!controller.signal.aborted) {
        this.scheduleReconnect();
      }
    } catch {
      if (!controller.signal.aborted) {
        this.scheduleReconnect();
      }
    }
  }

  private consumeFrames(input: string): string {
    const normalized = input.replace(/\r\n/g, '\n');
    const blocks = normalized.split('\n\n');
    const remainder = blocks.pop() ?? '';

    for (const block of blocks) {
      const dataLines: string[] = [];
      for (const rawLine of block.split('\n')) {
        if (rawLine.startsWith(':') || rawLine.length === 0) {
          continue;
        }
        if (rawLine.startsWith('data:')) {
          const content = rawLine.slice(5);
          dataLines.push(content.startsWith(' ') ? content.slice(1) : content);
        }
      }
      if (dataLines.length === 0) {
        continue;
      }
      const joined = dataLines.join('\n');
      try {
        const parsed = JSON.parse(joined) as Partial<WebHostEvent>;
        if (typeof parsed.pluginId === 'string' && typeof parsed.type === 'string') {
          const envelope: WebHostEvent = {
            pluginId: parsed.pluginId,
            type: parsed.type,
            payload: parsed.payload ?? null,
            timestamp:
              typeof parsed.timestamp === 'string' ? parsed.timestamp : new Date().toISOString(),
          };
          for (const listener of this.listeners) {
            try {
              listener(envelope);
            } catch {
              // Isolate subscriber errors.
            }
          }
        }
      } catch {
        // Ignore malformed SSE JSON payload.
      }
    }

    return remainder;
  }

  private scheduleReconnect(): void {
    if (!this.activeKey) {
      return;
    }
    this.controller = null;
    useShellStore.getState().setSseStatus('disconnected');
    const delay = RECONNECT_DELAYS_MS[Math.min(this.attempt, RECONNECT_DELAYS_MS.length - 1)];
    this.attempt += 1;
    this.reconnectTimer = window.setTimeout(() => {
      this.reconnectTimer = null;
      this.connect();
    }, delay);
  }
}

export const webEventStream = new WebEventStreamManager();

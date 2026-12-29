import type { LineItemDto, TipDto } from "./contracts";

// The builder's order as it is kept in the browser (slice 8, as the CLI keeps it in a file).
export interface Draft {
  lines: LineItemDto[];
  tip: TipDto;
  promo: string | null;
  lastTotal: number | null;
  pendingKey: string | null;
}

const KEY = "wizpizza.draft";

export class DraftStore {
  constructor(private readonly storage: Storage = window.localStorage) {}

  load(): Draft | null {
    const text = this.storage.getItem(KEY);
    if (text === null) return null;
    try {
      return JSON.parse(text) as Draft;
    } catch {
      return null;
    }
  }

  save(draft: Draft): void {
    this.storage.setItem(KEY, JSON.stringify(draft));
  }

  clear(): void {
    this.storage.removeItem(KEY);
  }
}

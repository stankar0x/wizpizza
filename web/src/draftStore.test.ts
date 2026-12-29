import { describe, it, expect } from "vitest";
import { DraftStore, type Draft } from "./draftStore";
import { memoryStorage } from "./test/memoryStorage";

const draft: Draft = {
  lines: [{ size: "large", quantity: 2, toppings: [] }],
  tip: { type: "percent", amount: 15 },
  promo: "SAVE5",
  lastTotal: 30,
  pendingKey: "key-9",
};

// Slice 8 in the browser: the draft is kept in local storage, as the CLI keeps it in a file.
describe("DraftStore", () => {
  it("is empty until a draft is saved", () => {
    expect(new DraftStore(memoryStorage()).load()).toBeNull();
  });

  it("keeps the draft across a reload and forgets it when cleared", () => {
    const storage = memoryStorage();
    new DraftStore(storage).save(draft);

    expect(new DraftStore(storage).load()).toEqual(draft);

    new DraftStore(storage).clear();
    expect(new DraftStore(storage).load()).toBeNull();
  });

  it("treats unreadable saved data as no draft", () => {
    const storage = memoryStorage();
    storage.setItem("wizpizza.draft", "{not json");

    expect(new DraftStore(storage).load()).toBeNull();
  });
});

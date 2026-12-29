import { describe, it, expect } from "vitest";
import { parseQuantity, parseTip, selectedToppingChoices } from "./draft";

// The same rules as the CLI's add and tip commands (slices 2 and 3).
describe("draft input", () => {
  it("reads a whole-number quantity and refuses anything else", () => {
    expect(parseQuantity("2")).toBe(2);
    expect(parseQuantity("two")).toBeNull();
    expect(parseQuantity("0")).toBeNull();
    expect(parseQuantity("-1")).toBeNull();
  });

  it("turns the ticked toppings into choices, with double marking a double", () => {
    expect(
      selectedToppingChoices({
        pepperoni: { selected: true, double: true },
        onions: { selected: false, double: false },
        bacon: { selected: true, double: false },
      }),
    ).toEqual([
      { topping: "pepperoni", double: true },
      { topping: "bacon", double: false },
    ]);
    expect(selectedToppingChoices({})).toEqual([]);
  });

  it("reads a tip in dollars, percent or none, and refuses anything else", () => {
    expect(parseTip("$2.50")).toEqual({ type: "dollars", amount: 2.5 });
    expect(parseTip("15%")).toEqual({ type: "percent", amount: 15 });
    expect(parseTip("none")).toEqual({ type: "none", amount: 0 });
    expect(parseTip("lots")).toBeNull();
  });
});

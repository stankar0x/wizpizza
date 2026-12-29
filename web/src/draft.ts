import type { ToppingChoiceDto, TipDto } from "./contracts";

// Input rules as the CLI applies them (slices 2 and 3). The service still has the final say on every value.

export function parseQuantity(text: string): number | null {
  const trimmed = text.trim();
  if (!/^\d+$/.test(trimmed)) return null;
  const value = Number(trimmed);
  return value >= 1 ? value : null;
}

// The toppings ticked on screen, as choices for the service. Order follows the menu.
export interface ToppingTick { selected: boolean; double: boolean }
export type ToppingSelection = Record<string, ToppingTick>;

export function selectedToppingChoices(selection: ToppingSelection): ToppingChoiceDto[] {
  return Object.entries(selection)
    .filter(([, tick]) => tick.selected)
    .map(([code, tick]) => ({ topping: code, double: tick.double }));
}

// "$2.50" is dollars, "15%" a percentage of the bill, "none" removes the tip. Anything else is not a tip.
export function parseTip(text: string): TipDto | null {
  const value = text.trim().toLowerCase();
  if (value === "none") return { type: "none", amount: 0 };
  if (value.startsWith("$") && isNumber(value.slice(1))) return { type: "dollars", amount: Number(value.slice(1)) };
  if (value.endsWith("%") && isNumber(value.slice(0, -1))) return { type: "percent", amount: Number(value.slice(0, -1)) };
  return null;
}

function isNumber(text: string): boolean {
  return /^\d+(\.\d+)?$/.test(text);
}

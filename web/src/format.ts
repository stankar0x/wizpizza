// Money is shown with two decimals, as the service's amounts are (ADR-0003). The UI never calculates a price.
export function money(amount: number): string {
  return `$${amount.toFixed(2)}`;
}

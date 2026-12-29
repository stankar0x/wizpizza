import type { MenuResponse, OrderResponse, QuoteResponse } from "../contracts";

export const menu: MenuResponse = {
  sizes: [
    { code: "small", name: "Small", price: 5 },
    { code: "large", name: "Large", price: 12 },
  ],
  toppingCategories: [{ code: "basic", name: "Basic", percentOfBasePrice: 8 }],
  toppings: [
    { code: "pepperoni", name: "Pepperoni", category: "basic", allowsDouble: true },
    { code: "onions", name: "Onions", category: "basic", allowsDouble: false },
  ],
};

export function quote(total: number): QuoteResponse {
  return {
    subtotal: total,
    tax: 0,
    tip: 0,
    total,
    lines: [{ description: "1 x Small pizza: Pepperoni", lineTotal: total }],
    discount: 0,
    promoCode: null,
    promoNotice: null,
  };
}

export function placed(orderId: string, status = "Not Started", version = 1): OrderResponse {
  return {
    orderId,
    status,
    version,
    quote: quote(5.75),
    lines: [{ size: "small", quantity: 1, toppings: [{ topping: "pepperoni", double: false }] }],
    tip: { type: "none", amount: 0 },
    promoCode: null,
  };
}

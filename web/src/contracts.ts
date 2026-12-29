// Wire types for the order service. They mirror WizPizza.Contracts (camelCase JSON). Change both together (ADR-0012).

export interface SizeDto { code: string; name: string; price: number }
export interface ToppingCategoryDto { code: string; name: string; percentOfBasePrice: number }
export interface ToppingDto { code: string; name: string; category: string; allowsDouble: boolean }

export interface MenuResponse {
  sizes: SizeDto[];
  toppingCategories: ToppingCategoryDto[];
  toppings: ToppingDto[];
}

export interface ToppingChoiceDto { topping: string; double: boolean }
export interface LineItemDto { size: string; quantity: number; toppings: ToppingChoiceDto[] | null }
export interface TipDto { type: "dollars" | "percent" | "none"; amount: number }

export interface QuoteRequest { lines: LineItemDto[]; tip: TipDto | null; promoCode: string | null }

export interface QuotedLineDto { description: string; lineTotal: number }
export interface QuoteResponse {
  subtotal: number;
  tax: number;
  tip: number;
  total: number;
  lines: QuotedLineDto[];
  discount: number;
  promoCode: string | null;
  promoNotice: string | null;
}

export interface SubmitOrderRequest { lines: LineItemDto[]; tip: TipDto | null; promoCode: string | null; expectedTotal: number }
export interface UpdateOrderRequest extends SubmitOrderRequest { version: number }

export interface OrderResponse {
  orderId: string;
  status: string;
  version: number;
  quote: QuoteResponse;
  lines: LineItemDto[];
  tip: TipDto;
  promoCode: string | null;
}

export interface ErrorResponse { errors: string[] }
export interface ConflictResponse { errors: string[]; quote: QuoteResponse | null }

import type {
  ConflictResponse,
  ErrorResponse,
  MenuResponse,
  OrderResponse,
  QuoteRequest,
  QuoteResponse,
  SubmitOrderRequest,
  UpdateOrderRequest,
} from "./contracts";

// What the UI needs from the order service. Components depend on this, not on HTTP (dependency inversion).
export interface OrderService {
  menu(): Promise<MenuResponse>;
  quote(request: QuoteRequest): Promise<QuoteResponse>;
  submit(request: SubmitOrderRequest, idempotencyKey: string): Promise<OrderResponse>;
  order(orderId: string): Promise<OrderResponse>;
  update(orderId: string, request: UpdateOrderRequest): Promise<OrderResponse>;
  cancel(orderId: string): Promise<OrderResponse>;
  advance(orderId: string): Promise<OrderResponse>;
}

// The service refused the request (400 or 404). errors are the messages for the customer.
export class ApiRefused extends Error {
  constructor(public readonly errors: string[]) {
    super(errors.join(" "));
  }
}

// The service refused because the order changed or the price moved. quote is the current price, when there is one.
export class ApiConflict extends Error {
  constructor(public readonly errors: string[], public readonly quote: QuoteResponse | null) {
    super(errors.join(" "));
  }
}

// The service did not answer.
export class ServiceUnreachable extends Error {
  constructor() {
    super("Cannot reach the order service.");
  }
}

// HTTP adapter for OrderService. Requests go to the same origin under /api, which nginx forwards (ADR-0012).
export class HttpOrderApi implements OrderService {
  constructor(
    private readonly baseUrl: string = "/api",
    private readonly fetcher: typeof fetch = (...args) => fetch(...args),
  ) {}

  menu(): Promise<MenuResponse> {
    return this.send<MenuResponse>("GET", "/menu");
  }

  quote(request: QuoteRequest): Promise<QuoteResponse> {
    return this.send<QuoteResponse>("POST", "/quotes", request);
  }

  submit(request: SubmitOrderRequest, idempotencyKey: string): Promise<OrderResponse> {
    return this.send<OrderResponse>("POST", "/orders", request, { "Idempotency-Key": idempotencyKey });
  }

  order(orderId: string): Promise<OrderResponse> {
    return this.send<OrderResponse>("GET", `/orders/${orderId}`);
  }

  update(orderId: string, request: UpdateOrderRequest): Promise<OrderResponse> {
    return this.send<OrderResponse>("PUT", `/orders/${orderId}`, request);
  }

  cancel(orderId: string): Promise<OrderResponse> {
    return this.send<OrderResponse>("POST", `/orders/${orderId}/cancel`);
  }

  advance(orderId: string): Promise<OrderResponse> {
    return this.send<OrderResponse>("POST", `/kitchen/orders/${orderId}/advance`);
  }

  private async send<T>(method: string, path: string, body?: unknown, extraHeaders: Record<string, string> = {}): Promise<T> {
    let response: Response;
    try {
      response = await this.fetcher(`${this.baseUrl}${path}`, {
        method,
        headers: { "Content-Type": "application/json", ...extraHeaders },
        body: body === undefined ? undefined : JSON.stringify(body),
      });
    } catch {
      throw new ServiceUnreachable();
    }

    if (response.status === 409) {
      const conflict = (await response.json()) as ConflictResponse;
      throw new ApiConflict(conflict.errors, conflict.quote);
    }
    if (response.status === 400 || response.status === 404) {
      const error = (await response.json()) as ErrorResponse;
      throw new ApiRefused(error.errors);
    }
    if (!response.ok) {
      throw new ServiceUnreachable();
    }
    return (await response.json()) as T;
  }
}

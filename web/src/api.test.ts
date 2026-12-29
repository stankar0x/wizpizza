import { describe, it, expect, vi } from "vitest";
import { HttpOrderApi, ApiConflict, ApiRefused, ServiceUnreachable } from "./api";
import { quote } from "./test/fixtures";

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

const line = { size: "small", quantity: 1, toppings: [] };

describe("HttpOrderApi", () => {
  it("posts a quote request as JSON to /api/quotes", async () => {
    const fetchMock = vi.fn(async (_url: string, _init?: RequestInit) => json(200, quote(5.75)));
    const api = new HttpOrderApi("/api", fetchMock as unknown as typeof fetch);

    const result = await api.quote({ lines: [line], tip: { type: "none", amount: 0 }, promoCode: null });

    expect(fetchMock.mock.calls[0][0]).toBe("/api/quotes");
    expect(fetchMock.mock.calls[0][1]?.method).toBe("POST");
    expect(result.total).toBe(5.75);
  });

  it("sends the submit with its Idempotency-Key header", async () => {
    const fetchMock = vi.fn(async (_url: string, _init?: RequestInit) => json(201, { orderId: "ord-1" }));
    const api = new HttpOrderApi("/api", fetchMock as unknown as typeof fetch);

    await api.submit({ lines: [line], tip: { type: "none", amount: 0 }, promoCode: null, expectedTotal: 5.75 }, "key-1");

    const headers = new Headers(fetchMock.mock.calls[0][1]?.headers);
    expect(headers.get("Idempotency-Key")).toBe("key-1");
  });

  it("turns a 409 into ApiConflict with the new quote", async () => {
    const fetchMock = vi.fn(async () => json(409, { errors: ["The price changed."], quote: quote(6) }));
    const api = new HttpOrderApi("/api", fetchMock as unknown as typeof fetch);

    const error = await api.submit({ lines: [line], tip: { type: "none", amount: 0 }, promoCode: null, expectedTotal: 5.75 }, "k").catch((e) => e);

    expect(error).toBeInstanceOf(ApiConflict);
    expect(error.quote.total).toBe(6);
  });

  it("turns a 400 into ApiRefused with the messages", async () => {
    const fetchMock = vi.fn(async () => json(400, { errors: ["Onions cannot be doubled."] }));
    const api = new HttpOrderApi("/api", fetchMock as unknown as typeof fetch);

    const error = await api.quote({ lines: [line], tip: null, promoCode: null }).catch((e) => e);

    expect(error).toBeInstanceOf(ApiRefused);
    expect(error.errors).toEqual(["Onions cannot be doubled."]);
  });

  it("reports a service that cannot be reached", async () => {
    const fetchMock = vi.fn(async () => {
      throw new TypeError("Failed to fetch");
    });
    const api = new HttpOrderApi("/api", fetchMock as unknown as typeof fetch);

    await expect(api.menu()).rejects.toBeInstanceOf(ServiceUnreachable);
  });
});

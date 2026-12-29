import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, it, expect, vi } from "vitest";
import { BuilderView } from "./BuilderView";
import { DraftStore } from "../draftStore";
import { ApiConflict, ServiceUnreachable, type OrderService } from "../api";
import { memoryStorage } from "../test/memoryStorage";
import { menu, placed, quote } from "../test/fixtures";

// Slices 2 to 8 in the browser: the builder does what the CLI's add, remove, tip, promo, send and resume do.
function fakeService(overrides: Partial<OrderService> = {}): OrderService {
  return {
    menu: vi.fn(async () => menu),
    quote: vi.fn(async () => quote(5.75)),
    submit: vi.fn(async () => placed("ord-1")),
    order: vi.fn(async () => placed("ord-1")),
    update: vi.fn(async () => placed("ord-1", "Not Started", 2)),
    cancel: vi.fn(async () => placed("ord-1", "Cancelled", 2)),
    advance: vi.fn(async () => placed("ord-1", "Started", 2)),
    ...overrides,
  };
}

function renderBuilder(service: OrderService, store = new DraftStore(memoryStorage()), loaded?: ReturnType<typeof placed>) {
  render(<BuilderView service={service} store={store} loaded={loaded ?? null} />);
  return store;
}

async function addPizza(user: ReturnType<typeof userEvent.setup>, size: string, topping?: string) {
  await screen.findByRole("option", { name: "Small" });
  await user.selectOptions(screen.getByLabelText("Size"), size);
  if (topping) await user.click(screen.getByRole("checkbox", { name: topping }));
  await user.click(screen.getByRole("button", { name: "Add" }));
}

describe("BuilderView", () => {
  it("adds a pizza, prices it with the service and shows the total", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service);

    await addPizza(user, "small", "Pepperoni");

    expect(await screen.findByText("Total: $5.75")).toBeInTheDocument();
    expect(service.quote).toHaveBeenCalledWith(
      expect.objectContaining({
        lines: [{ size: "small", quantity: 1, toppings: [{ topping: "pepperoni", double: false }] }],
      }),
    );
  });

  it("adds a double when Double is ticked, and offers no Double for onions", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service);
    await screen.findByRole("option", { name: "Small" });

    expect(screen.queryByRole("checkbox", { name: "Double Onions" })).not.toBeInTheDocument();
    await user.click(screen.getByRole("checkbox", { name: "Double Pepperoni" }));
    await user.click(screen.getByRole("button", { name: "Add" }));

    await screen.findByText("Total: $5.75");
    expect(service.quote).toHaveBeenCalledWith(
      expect.objectContaining({ lines: [{ size: "small", quantity: 1, toppings: [{ topping: "pepperoni", double: true }] }] }),
    );
  });

  it("removes the numbered line and prices what is left", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service);
    await addPizza(user, "small", "Pepperoni");
    await addPizza(user, "large");

    await user.click(await screen.findByRole("button", { name: "Remove line 1" }));

    const lastRequest = vi.mocked(service.quote).mock.calls.at(-1)![0];
    expect(lastRequest.lines).toEqual([{ size: "large", quantity: 1, toppings: [] }]);
  });

  it("shows a changed price and confirms it with the same key on the next send", async () => {
    const user = userEvent.setup();
    const service = fakeService({
      submit: vi
        .fn()
        .mockRejectedValueOnce(new ApiConflict(["The price changed."], quote(6)))
        .mockResolvedValueOnce(placed("ord-1")),
    });
    renderBuilder(service);
    await addPizza(user, "small", "Pepperoni");

    await user.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText("The price changed. Review the new total, then send again to confirm it.")).toBeInTheDocument();
    expect(screen.getByText("Total: $6.00")).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText(/Order sent. Your order number is ord-1/)).toBeInTheDocument();

    const [first, second] = vi.mocked(service.submit).mock.calls;
    expect(first[1]).toBe(second[1]);
    expect(second[0].expectedTotal).toBe(6);
  });

  it("keeps the key when the service cannot be reached, so a retry cannot place the order twice", async () => {
    const user = userEvent.setup();
    const service = fakeService({
      submit: vi.fn().mockRejectedValueOnce(new ServiceUnreachable()).mockResolvedValueOnce(placed("ord-1")),
    });
    renderBuilder(service);
    await addPizza(user, "small", "Pepperoni");

    await user.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText(/Cannot reach the order service/)).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Send" }));
    expect(await screen.findByText(/Order sent/)).toBeInTheDocument();

    const [first, second] = vi.mocked(service.submit).mock.calls;
    expect(first[1]).toBe(second[1]);
  });

  it("refuses a second send or a change once the order has been sent, as the CLI does", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service);
    await addPizza(user, "small", "Pepperoni");
    await user.click(screen.getByRole("button", { name: "Send" }));
    await screen.findByText(/Order sent/);

    await user.click(screen.getByRole("button", { name: "Send" }));
    await user.click(screen.getByRole("button", { name: "Remove line 1" }));

    expect(await screen.findByText("This order has already been sent as ord-1. Use Look up order to change it.")).toBeInTheDocument();
    expect(service.submit).toHaveBeenCalledTimes(1);
    expect(service.quote).toHaveBeenCalledTimes(1);
  });

  it("sends nothing for an empty order", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service);

    await user.click(screen.getByRole("button", { name: "Send" }));

    expect(await screen.findByText("Your order is empty.")).toBeInTheDocument();
    expect(service.submit).not.toHaveBeenCalled();
  });

  it("offers an unconfirmed send from a saved draft, and sends it with the saved key when confirmed", async () => {
    const user = userEvent.setup();
    const store = new DraftStore(memoryStorage());
    store.save({
      lines: [{ size: "small", quantity: 1, toppings: [{ topping: "pepperoni", double: false }] }],
      tip: { type: "none", amount: 0 },
      promo: null,
      lastTotal: 5.75,
      pendingKey: "key-1",
    });
    const service = fakeService();
    renderBuilder(service, store);

    expect(await screen.findByText("This order was not confirmed as sent. Send it now?")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Send it now" }));

    expect(await screen.findByText(/Order sent/)).toBeInTheDocument();
    expect(vi.mocked(service.submit).mock.calls[0][1]).toBe("key-1");
  });

  it("restores an order in progress without asking to send it", async () => {
    const store = new DraftStore(memoryStorage());
    store.save({
      lines: [{ size: "small", quantity: 1, toppings: [] }],
      tip: { type: "none", amount: 0 },
      promo: null,
      lastTotal: 5,
      pendingKey: null,
    });
    renderBuilder(fakeService(), store);

    expect(await screen.findByText("Loaded your order from an earlier session.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Send it now" })).not.toBeInTheDocument();
  });

  it("saves changes to a loaded placed order with the version it was based on", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    renderBuilder(service, new DraftStore(memoryStorage()), placed("ord-1"));
    await screen.findByText(/Editing order ord-1/);
    await addPizza(user, "large");

    await user.click(await screen.findByRole("button", { name: "Save changes" }));

    expect(await screen.findByText(/Order ord-1 saved/)).toBeInTheDocument();
    const [id, request] = vi.mocked(service.update).mock.calls[0];
    expect(id).toBe("ord-1");
    expect(request.version).toBe(1);
  });
});

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, it, expect, vi } from "vitest";
import { LookUpView } from "./LookUpView";
import { ApiRefused, type OrderService } from "../api";
import { placed } from "../test/fixtures";

// Slice 6 in the browser: look up, edit, cancel and kitchen advance.
function fakeService(overrides: Partial<OrderService> = {}): OrderService {
  return {
    menu: vi.fn(),
    quote: vi.fn(),
    submit: vi.fn(),
    order: vi.fn(async () => placed("ord-1")),
    update: vi.fn(),
    cancel: vi.fn(async () => placed("ord-1", "Cancelled", 2)),
    advance: vi.fn(async () => placed("ord-1", "Started", 2)),
    ...overrides,
  };
}

async function lookUp(user: ReturnType<typeof userEvent.setup>, service: OrderService) {
  render(<LookUpView service={service} onEdit={() => {}} />);
  await user.type(screen.getByLabelText("Order number"), "ord-1");
  await user.click(screen.getByRole("button", { name: "Look up" }));
  await screen.findByText("Status: Not Started");
}

describe("LookUpView", () => {
  it("looks an order up and shows its status and total", async () => {
    const user = userEvent.setup();
    const service = fakeService();

    await lookUp(user, service);

    expect(service.order).toHaveBeenCalledWith("ord-1");
    expect(screen.getByText("Total: $5.75")).toBeInTheDocument();
  });

  it("cancels the order it is showing", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    await lookUp(user, service);

    await user.click(screen.getByRole("button", { name: "Cancel order" }));

    expect(await screen.findByText("Status: Cancelled")).toBeInTheDocument();
    expect(service.cancel).toHaveBeenCalledWith("ord-1");
  });

  it("advances the order in the kitchen", async () => {
    const user = userEvent.setup();
    const service = fakeService();
    await lookUp(user, service);

    await user.click(screen.getByRole("button", { name: "Advance in kitchen" }));

    expect(await screen.findByText("Status: Started")).toBeInTheDocument();
    expect(service.advance).toHaveBeenCalledWith("ord-1");
  });

  it("shows the service's refusal when the order cannot be cancelled", async () => {
    const user = userEvent.setup();
    const service = fakeService({
      cancel: vi.fn().mockRejectedValue(new ApiRefused(["Only orders that have not started can be cancelled."])),
    });
    await lookUp(user, service);

    await user.click(screen.getByRole("button", { name: "Cancel order" }));

    expect(await screen.findByText("Only orders that have not started can be cancelled.")).toBeInTheDocument();
  });
});

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, it, expect, vi } from "vitest";
import { App } from "./App";
import { DraftStore } from "./draftStore";
import { memoryStorage } from "./test/memoryStorage";
import { menu } from "./test/fixtures";
import type { OrderService } from "./api";

function fakeService(): OrderService {
  return {
    menu: vi.fn(async () => menu),
    quote: vi.fn(),
    submit: vi.fn(),
    order: vi.fn(),
    update: vi.fn(),
    cancel: vi.fn(),
    advance: vi.fn(),
  };
}

// The shell: a header with the name, and a navigation menu for the two screens.
describe("App", () => {
  it("shows the WizPizza header and a navigation menu", () => {
    render(<App service={fakeService()} store={new DraftStore(memoryStorage())} />);

    expect(screen.getByRole("heading", { name: "WizPizza" })).toBeInTheDocument();
    expect(screen.getByRole("navigation")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Order builder" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Look up order" })).toBeInTheDocument();
  });

  it("switches to the look-up screen from the navigation menu", async () => {
    const user = userEvent.setup();
    render(<App service={fakeService()} store={new DraftStore(memoryStorage())} />);

    await user.click(screen.getByRole("button", { name: "Look up order" }));

    expect(screen.getByLabelText("Order number")).toBeInTheDocument();
  });
});

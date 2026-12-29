import { useState } from "react";
import { ApiConflict, ApiRefused, ServiceUnreachable, type OrderService } from "../api";
import { money } from "../format";
import type { OrderResponse } from "../contracts";

interface Props {
  service: OrderService;
  // Opens the order in the builder so it can be changed and saved (slice 6).
  onEdit: (order: OrderResponse) => void;
}

// Look up a placed order, then cancel it, move it on in the kitchen, or edit it.
export function LookUpView({ service, onEdit }: Props) {
  const [orderId, setOrderId] = useState("");
  const [order, setOrder] = useState<OrderResponse | null>(null);
  const [messages, setMessages] = useState<string[]>([]);

  async function run(action: () => Promise<OrderResponse>) {
    try {
      setOrder(await action());
      setMessages([]);
    } catch (error) {
      if (error instanceof ApiRefused || error instanceof ApiConflict) {
        setMessages(error.errors);
      } else if (error instanceof ServiceUnreachable) {
        setMessages(["Cannot reach the order service. Is it running?"]);
      } else {
        throw error;
      }
    }
  }

  return (
    <section>
      <h2>Look up order</h2>
      <div className="row">
        <label>
          Order number <input value={orderId} onChange={(e) => setOrderId(e.target.value.trim())} />
        </label>
        <button onClick={() => run(() => service.order(orderId))}>Look up</button>
      </div>

      {order && (
        <div>
          <p>Status: {order.status}</p>
          <p>Total: {money(order.quote.total)}</p>
          <div className="row">
            <button onClick={() => onEdit(order)}>Edit order</button>
            <button onClick={() => run(() => service.cancel(order.orderId))}>Cancel order</button>
            <button onClick={() => run(() => service.advance(order.orderId))}>Advance in kitchen</button>
          </div>
        </div>
      )}

      {messages.map((message, index) => (
        <p key={index} role="status">
          {message}
        </p>
      ))}
    </section>
  );
}

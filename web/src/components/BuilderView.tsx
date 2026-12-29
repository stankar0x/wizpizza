import { useEffect, useState } from "react";
import { ApiConflict, ApiRefused, ServiceUnreachable, type OrderService } from "../api";
import { parseQuantity, parseTip, selectedToppingChoices, type ToppingSelection } from "../draft";
import { DraftStore, type Draft } from "../draftStore";
import { money } from "../format";
import type { LineItemDto, MenuResponse, OrderResponse, QuoteResponse, TipDto } from "../contracts";

interface Props {
  service: OrderService;
  store: DraftStore;
  // A placed order being changed (slice 6). Changes are kept on screen until Save changes is pressed.
  loaded: OrderResponse | null;
}

// The order builder: the same actions as the CLI (add, remove, tip, promo, show, send, edit and save, resume).
export function BuilderView({ service, store, loaded }: Props) {
  const [menu, setMenu] = useState<MenuResponse | null>(null);
  const [lines, setLines] = useState<LineItemDto[]>(loaded?.lines ?? []);
  const [tip, setTip] = useState<TipDto>(loaded?.tip ?? { type: "none", amount: 0 });
  const [promo, setPromo] = useState<string | null>(loaded?.promoCode ?? null);
  const [quote, setQuote] = useState<QuoteResponse | null>(loaded?.quote ?? null);
  const [lastTotal, setLastTotal] = useState<number | null>(loaded ? loaded.quote.total : null);
  const [pendingKey, setPendingKey] = useState<string | null>(null);
  const [editing, setEditing] = useState<OrderResponse | null>(loaded);
  const [messages, setMessages] = useState<string[]>([]);
  const [resumeOffer, setResumeOffer] = useState(false);
  const [quantity, setQuantity] = useState("1");
  const [size, setSize] = useState("small");
  // Toppings are ticked on screen. Each one can be single or double, where the menu allows a double.
  const [toppingSelection, setToppingSelection] = useState<ToppingSelection>({});
  const [tipText, setTipText] = useState("");
  const [promoText, setPromoText] = useState("");
  // Set once the service has placed the order. The CLI refuses changes to a sent order the same way (slice 5).
  const [sentId, setSentId] = useState<string | null>(null);

  function refuseIfSent(): boolean {
    if (sentId === null) return false;
    setMessages([`This order has already been sent as ${sentId}. Use Look up order to change it.`]);
    return true;
  }

  useEffect(() => {
    service.menu().then(
      (loadedMenu) => {
        setMenu(loadedMenu);
        setToppingSelection(Object.fromEntries(loadedMenu.toppings.map((t) => [t.code, { selected: false, double: false }])));
        setSize((current) => (loadedMenu.sizes.some((s) => s.code === current) ? current : loadedMenu.sizes[0]?.code ?? ""));
      },
      () => setMessages(["Cannot reach the order service. Is it running?"]),
    );
  }, [service]);

  // Slice 8: resume a draft saved by an earlier visit (ADR-0008). A saved, unconfirmed send is offered again with its key.
  useEffect(() => {
    if (loaded) return;
    const saved = store.load();
    if (!saved) return;

    setLines(saved.lines);
    setTip(saved.tip);
    setPromo(saved.promo);
    setLastTotal(saved.lastTotal);
    setPendingKey(saved.pendingKey);
    service.quote({ lines: saved.lines, tip: saved.tip, promoCode: saved.promo }).then(
      (current) => {
        setQuote(current);
        setLastTotal(current.total);
        if (saved.pendingKey === null) {
          setMessages(["Loaded your order from an earlier session."]);
          return;
        }
        const moved = current.total !== saved.lastTotal;
        setMessages([
          "Loaded your order from an earlier session.",
          ...(moved ? ["The price has changed since you started this order."] : []),
        ]);
        setResumeOffer(true);
      },
      () => setMessages(["Loaded your order from an earlier session.", "Cannot reach the order service. The total is out of date."]),
    );
    // Runs once, when the screen opens.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Keeps the draft in the browser after each change, as the CLI keeps its state file (slice 8).
  function keep(next: Draft) {
    if (editing) return;
    if (next.lines.length === 0) store.clear();
    else store.save(next);
  }

  // Prices the candidate order. If the service accepts it, it becomes the order. If it refuses it, nothing changes.
  async function reprice(candidate: LineItemDto[], nextTip: TipDto, nextPromo: string | null): Promise<boolean> {
    if (refuseIfSent()) return false;
    if (candidate.length === 0) {
      setLines([]);
      setTip(nextTip);
      setPromo(nextPromo);
      setQuote(null);
      setLastTotal(0);
      setPendingKey(null);
      keep({ lines: [], tip: nextTip, promo: nextPromo, lastTotal: 0, pendingKey: null });
      setMessages(["Your order is empty."]);
      return true;
    }

    try {
      const current = await service.quote({ lines: candidate, tip: nextTip, promoCode: nextPromo });
      setLines(candidate);
      setTip(nextTip);
      setPromo(nextPromo);
      setQuote(current);
      setLastTotal(current.total);
      setPendingKey(null);
      setMessages([]);
      keep({ lines: candidate, tip: nextTip, promo: nextPromo, lastTotal: current.total, pendingKey: null });
      return true;
    } catch (error) {
      if (error instanceof ApiRefused) {
        setMessages(["Order not changed:", ...error.errors]);
      } else if (error instanceof ServiceUnreachable) {
        setLines(candidate);
        setTip(nextTip);
        setPromo(nextPromo);
        setMessages([
          "Cannot reach the order service. The total is out of date.",
          ...(lastTotal === null ? [] : [`Last known total: ${money(lastTotal)}`]),
        ]);
        keep({ lines: candidate, tip: nextTip, promo: nextPromo, lastTotal, pendingKey: null });
      } else {
        throw error;
      }
      return false;
    }
  }

  async function add() {
    const count = parseQuantity(quantity);
    if (count === null) {
      setMessages(["Quantity must be a whole number."]);
      return;
    }
    const priced = await reprice([...lines, { size, quantity: count, toppings: selectedToppingChoices(toppingSelection) }], tip, promo);
    if (priced) {
      // The ticks belonged to the pizza just added, so the next pizza starts with none ticked.
      setToppingSelection((current) => Object.fromEntries(Object.keys(current).map((code) => [code, { selected: false, double: false }])));
    }
  }

  async function remove(index: number) {
    await reprice(lines.filter((_, i) => i !== index), tip, promo);
  }

  async function setTipFromText() {
    const parsed = parseTip(tipText);
    if (parsed === null) {
      setMessages(["Tip must be like $2.50, 15%, or none."]);
      return;
    }
    if (lines.length === 0) {
      setTip(parsed);
      setMessages(["Tip set. Add pizzas to see the total."]);
      return;
    }
    await reprice(lines, parsed, promo);
  }

  async function setPromoFromText() {
    const code = promoText.trim().toUpperCase();
    const next = code === "" || code === "NONE" ? null : code;
    if (promo !== null && next !== null && promo !== next) {
      setMessages([`Only one promo code per order. Remove ${promo} with 'promo none' first.`]);
      return;
    }
    if (lines.length === 0) {
      setPromo(next);
      setMessages([next === null ? "Promo removed." : `Promo ${next} set. Add pizzas to see the total.`]);
      return;
    }
    await reprice(lines, tip, next);
  }

  // Sends the order once per key. A retry reuses the key, so the order cannot be placed twice (ADR-0008).
  async function send() {
    if (refuseIfSent()) return;
    if (lines.length === 0) {
      setMessages(["Your order is empty."]);
      return;
    }
    if (lastTotal === null) {
      setMessages(["There is no price yet. Add a pizza first."]);
      return;
    }

    const key = pendingKey ?? crypto.randomUUID();
    setPendingKey(key);
    setResumeOffer(false);
    keep({ lines, tip, promo, lastTotal, pendingKey: key });

    try {
      const placed = await service.submit({ lines, tip, promoCode: promo, expectedTotal: lastTotal }, key);
      setPendingKey(null);
      setSentId(placed.orderId);
      store.clear();
      setMessages([`Order sent. Your order number is ${placed.orderId}. Status: ${placed.status}.`]);
    } catch (error) {
      if (error instanceof ApiConflict && error.quote) {
        setLastTotal(error.quote.total);
        setQuote(error.quote);
        keep({ lines, tip, promo, lastTotal: error.quote.total, pendingKey: key });
        setMessages(["The price changed. Review the new total, then send again to confirm it."]);
      } else if (error instanceof ApiConflict || error instanceof ApiRefused) {
        setPendingKey(null);
        keep({ lines, tip, promo, lastTotal, pendingKey: null });
        setMessages(["Order not sent:", ...error.errors]);
      } else if (error instanceof ServiceUnreachable) {
        setMessages(["Cannot reach the order service. Send again to retry; the order will not be duplicated."]);
      } else {
        throw error;
      }
    }
  }

  // Saves the changes to a placed order, based on the version and total the customer last saw (slice 6).
  async function saveChanges() {
    if (!editing) return;
    try {
      const updated = await service.update(editing.orderId, {
        version: editing.version,
        lines,
        tip,
        promoCode: promo,
        expectedTotal: lastTotal ?? 0,
      });
      setEditing(updated);
      setQuote(updated.quote);
      setLastTotal(updated.quote.total);
      setMessages([`Order ${updated.orderId} saved.`]);
    } catch (error) {
      if (error instanceof ApiConflict && error.quote) {
        setLastTotal(error.quote.total);
        setQuote(error.quote);
        setMessages(["The price changed. Review the new total, then save again to confirm it."]);
      } else if (error instanceof ApiConflict || error instanceof ApiRefused) {
        setMessages(error.errors);
      } else if (error instanceof ServiceUnreachable) {
        setMessages(["Cannot reach the order service. The change is not saved."]);
      } else {
        throw error;
      }
    }
  }

  return (
    <section>
      <h2>Order builder</h2>
      {editing && <p>Editing order {editing.orderId}. Changes are kept here until you save.</p>}

      <div className="builder">
        <div className="form">
          <label>
            Quantity <input value={quantity} onChange={(e) => setQuantity(e.target.value)} />
          </label>
          <label>
            Size
            <select value={size} onChange={(e) => setSize(e.target.value)}>
              {menu?.sizes.map((s) => (
                <option key={s.code} value={s.code}>
                  {s.name}
                </option>
              ))}
            </select>
          </label>
          <button onClick={add}>Add</button>
        </div>

        <fieldset className="toppings">
          <legend>Toppings</legend>
          {menu?.toppings.map((topping) => {
            const tick = toppingSelection[topping.code] ?? { selected: false, double: false };
            return (
              <div key={topping.code} className="topping">
                <label>
                  <input
                    type="checkbox"
                    checked={tick.selected}
                    onChange={(e) =>
                      setToppingSelection((current) => ({
                        ...current,
                        [topping.code]: { selected: e.target.checked, double: e.target.checked ? tick.double : false },
                      }))
                    }
                  />
                  {topping.name}
                </label>
                {topping.allowsDouble && (
                  <label>
                    <input
                      type="checkbox"
                      checked={tick.double}
                      onChange={(e) =>
                        setToppingSelection((current) => ({
                          ...current,
                          [topping.code]: { selected: e.target.checked || tick.selected, double: e.target.checked },
                        }))
                      }
                    />
                    Double {topping.name}
                  </label>
                )}
              </div>
            );
          })}
        </fieldset>
      </div>

      {lines.length > 0 && (
        <ol>
          {lines.map((line, index) => (
            <li key={index}>
              {quote?.lines[index]?.description ?? `${line.quantity} x ${line.size}`}
              {quote?.lines[index] && ` ${money(quote.lines[index].lineTotal)}`}{" "}
              <button onClick={() => remove(index)}>Remove line {index + 1}</button>
            </li>
          ))}
        </ol>
      )}

      {quote && (
        <div>
          <p>Subtotal: {money(quote.subtotal)}</p>
          {quote.discount > 0 && <p>Discount ({quote.promoCode}): -{money(quote.discount)}</p>}
          {quote.promoNotice && <p>Note: {quote.promoNotice}</p>}
          <p>Tax: {money(quote.tax)}</p>
          <p>Tip: {money(quote.tip)}</p>
          <p>Total: {money(quote.total)}</p>
        </div>
      )}

      <div className="row">
        <label>
          Tip <input value={tipText} onChange={(e) => setTipText(e.target.value)} />
        </label>
        <button onClick={setTipFromText}>Set tip</button>
        <label>
          Promo code <input value={promoText} onChange={(e) => setPromoText(e.target.value)} />
        </label>
        <button onClick={setPromoFromText}>Set promo</button>
      </div>

      <div className="row">
        {editing ? <button onClick={saveChanges}>Save changes</button> : <button onClick={send}>Send</button>}
      </div>

      {messages.map((message, index) => (
        <p key={index} role="status">
          {message}
        </p>
      ))}
      {resumeOffer && (
        <div>
          <p>This order was not confirmed as sent. Send it now?</p>
          <button onClick={send}>Send it now</button>
        </div>
      )}
    </section>
  );
}

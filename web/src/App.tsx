import { useState } from "react";
import type { OrderService } from "./api";
import { DraftStore } from "./draftStore";
import { BuilderView } from "./components/BuilderView";
import { LookUpView } from "./components/LookUpView";
import type { OrderResponse } from "./contracts";

type Screen = "builder" | "lookup";

interface Props {
  service: OrderService;
  store: DraftStore;
}

// The shell: a header with the name, a navigation menu, and one screen at a time.
export function App({ service, store }: Props) {
  const [screen, setScreen] = useState<Screen>("builder");
  const [loaded, setLoaded] = useState<OrderResponse | null>(null);

  function openForEdit(order: OrderResponse) {
    setLoaded(order);
    setScreen("builder");
  }

  return (
    <div className="page">
      <header>
        <h1>WizPizza</h1>
      </header>
      <nav>
        <button onClick={() => { setLoaded(null); setScreen("builder"); }}>Order builder</button>
        <button onClick={() => setScreen("lookup")}>Look up order</button>
      </nav>
      <main>
        {screen === "builder" ? (
          <BuilderView key={loaded?.orderId ?? "new"} service={service} store={store} loaded={loaded} />
        ) : (
          <LookUpView service={service} onEdit={openForEdit} />
        )}
      </main>
    </div>
  );
}

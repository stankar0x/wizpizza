import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "./styles.css";
import { App } from "./App";
import { HttpOrderApi } from "./api";
import { DraftStore } from "./draftStore";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <App service={new HttpOrderApi("/api")} store={new DraftStore()} />
  </StrictMode>,
);

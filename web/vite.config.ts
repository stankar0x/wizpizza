import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";

// In development, /api is forwarded to the order service on port 8080, as nginx does in the container (ADR-0012).
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      "/api": {
        target: "http://localhost:8080",
        rewrite: (path) => path.replace(/^\/api/, ""),
      },
    },
  },
  test: {
    environment: "jsdom",
    setupFiles: ["./src/test/setup.ts"],
  },
});

import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { port: 5173 }, // must match the API's Cors:AllowedOrigins and the Entra redirect URI
  test: {
    environment: "jsdom",
    setupFiles: ["./src/test/setup.ts"],
  },
});

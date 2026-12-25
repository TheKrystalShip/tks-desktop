import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Served by the front at its own address (Front:PageDirectory) to the app's invisible web view, and to nobody else.
export default defineConfig({
  plugins: [react()],
  build: { outDir: "dist", target: "es2022", chunkSizeWarningLimit: 2500 },
  test: { environment: "jsdom", server: { deps: { inline: [/@thekrystalship/] } } },
});

import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Two pages, the voice with the words beside the bubble and the settings. Served by the front at its own address (Front:PageDirectory) to the app's web views, and to nobody else.
export default defineConfig({
  plugins: [react()],
  build: { rollupOptions: { input: ["index.html", "settings.html"] }, outDir: "dist", target: "es2022", chunkSizeWarningLimit: 2500 },
  test: { environment: "jsdom", server: { deps: { inline: [/@thekrystalship/] } } },
});

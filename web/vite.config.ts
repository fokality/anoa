import { defineConfig } from "vite";
import solid from "vite-plugin-solid";

// `npm run dev` proxies /api to a locally running Anoa.Server (default port 8080).
export default defineConfig({
  plugins: [solid()],
  build: {
    outDir: "../src/Anoa.Server/wwwroot",
    emptyOutDir: true,
    target: "es2022",
  },
  server: {
    proxy: { "/api": process.env.ANOA_API ?? "http://localhost:8080" },
  },
});

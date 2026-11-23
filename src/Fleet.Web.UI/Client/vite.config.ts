import { defineConfig } from 'vite';

// Builds the dashboard scripts into the site's wwwroot/dist. The Vite manifest
// (wwwroot/dist/.vite/manifest.json) maps each entry to its hashed files; the
// <vite-entry> tag helper in Fleet.Web.Website reads it to render the tags.
export default defineConfig(({ mode }) => ({
  base: '/dist/',
  publicDir: false,
  build: {
    outDir: '../wwwroot/dist',
    emptyOutDir: true,
    manifest: true,
    sourcemap: mode === 'development',
    minify: mode !== 'development',
    target: 'es2022',
    // MapLibre GL (about 1.1 MB, 300 kB gzipped) is its own chunk, loaded only when the map starts.
    chunkSizeWarningLimit: 1200,
    rollupOptions: {
      input: {
        fleet: 'src/fleet.ts',
      },
    },
  },
}));

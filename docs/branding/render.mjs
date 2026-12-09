// Renders the GitHub graphics into docs/branding/: banner.png (README header, 1280x400 at 2x) and
// social-preview.png (1280x640, the repository's social preview), and the site's link preview image
// Frontend/public/og/ssskl.jpg (1200x630, Open Graph).
// Run from the repo root after changing the HTML or the app icon: node docs/branding/render.mjs
// Uses the Frontend's Playwright (npm ci and npm run e2e:install in Frontend/ first).
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const require = createRequire(join(root, 'Frontend', 'package.json'));
// The Frontend's copy, or a global `playwright` when Frontend/node_modules isn't installed.
let chromium;
try {
  ({ chromium } = require('@playwright/test'));
} catch {
  ({ chromium } = require('playwright'));
}

const graphics = [
  // 2x so the README banner stays sharp on high-density screens; GitHub scales it to the column width.
  { page: 'banner.html', file: 'banner.png', width: 1280, height: 400, scale: 2 },
  // GitHub wants 1280x640 exactly (it shows the image as-is in link previews).
  { page: 'social-preview.html', file: 'social-preview.png', width: 1280, height: 640, scale: 1 },
  // Open Graph: 1200x630 is what WhatsApp, Facebook and the like show; a JPEG keeps it well under WhatsApp's
  // 300 KB limit. index.html and the API's event share pages (EventSharePage) point to it.
  { page: 'og-image.html', file: '../../Frontend/public/og/ssskl.jpg', width: 1200, height: 630, scale: 1, quality: 88 },
];

const browser = await chromium.launch();
try {
  for (const g of graphics) {
    const page = await browser.newPage({ viewport: { width: g.width, height: g.height }, deviceScaleFactor: g.scale });
    await page.goto(pathToFileURL(join(here, g.page)).href);
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot(g.quality ? { path: join(here, g.file), type: 'jpeg', quality: g.quality } : { path: join(here, g.file) });
    await page.close();
    console.log(`${g.file} (${g.width * g.scale}x${g.height * g.scale})`);
  }
} finally {
  await browser.close();
}

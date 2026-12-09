// Renders the Google Play store graphics into Mobile/fastlane/metadata/android/nl-NL/images/, where fastlane
// supply looks for them: featureGraphic.png (1024x500) and icon.png (512x512).
// Run from the repo root after changing the HTML or the app icon: node Mobile/screenshots/store-graphics/render.mjs
// Uses the Frontend's Playwright (npm ci and npm run e2e:install in Frontend/ first).
import { createRequire } from 'node:module';
import { mkdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..', '..');
const require = createRequire(join(root, 'Frontend', 'package.json'));
// The Frontend's copy, or a global `playwright` when Frontend/node_modules isn't installed.
let chromium;
try {
  ({ chromium } = require('@playwright/test'));
} catch {
  ({ chromium } = require('playwright'));
}

const out = join(root, 'Mobile', 'fastlane', 'metadata', 'android', 'nl-NL', 'images');
mkdirSync(out, { recursive: true });

const graphics = [
  { page: 'feature-graphic.html', file: 'featureGraphic.png', width: 1024, height: 500 },
  { page: 'icon.html', file: 'icon.png', width: 512, height: 512 },
];

const browser = await chromium.launch();
try {
  for (const g of graphics) {
    // Device scale 1: Play wants these exact pixel sizes.
    const page = await browser.newPage({ viewport: { width: g.width, height: g.height }, deviceScaleFactor: 1 });
    await page.goto(pathToFileURL(join(here, g.page)).href);
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: join(out, g.file), omitBackground: false });
    await page.close();
    console.log(`${g.file} (${g.width}x${g.height})`);
  }
} finally {
  await browser.close();
}

// Prints guide.html to icd-tools-guide.pdf. Needs Playwright with Chromium: node docs/user-guide/build.mjs
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const file = (name) => fileURLToPath(new URL(name, import.meta.url));
const browser = await chromium.launch();
const page = await browser.newPage();
await page.goto(new URL('guide.html', import.meta.url).href);
await page.pdf({
  path: file('icd-tools-guide.pdf'),
  preferCSSPageSize: true,
  printBackground: true,
  outline: true,
  tagged: true,
  displayHeaderFooter: true,
  headerTemplate: '<span></span>',
  footerTemplate:
    '<div style="font:8px sans-serif;color:#667;width:100%;padding:0 15mm;display:flex;justify-content:space-between"><span>icd-tools: Beginner\'s Guide</span><span class="pageNumber"></span></div>',
});
await browser.close();

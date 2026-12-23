#!/usr/bin/env node
/*
 * tools/icons.js — every icon and logo file of MatLan, made from the icon system of the Mat family
 * (Matthix.Apps docs/ICONS.md: one main colour as a tile, the motif in white with steps).
 *
 * The sources are in branding/ (never draw a derived file by hand):
 *   icon.svg         the tile, 256 grid (catalog: proposals/icon-system/icons/Matlan.svg)
 *   icon-bleed.svg   the same drawing, the tile fills the square (maskable PWA icon, apple-touch-icon)
 *   icon-small.svg   for 16 and 32 px: the two speech bubbles without their lines, drawn by hand
 *   icon-mono.svg    one colour (currentColor), drawn by hand: the icon system has no mono variant
 * The motif itself lives in the catalog (Matthix.Apps tools/icon-system/motifs/10-mat-a.mjs, id MatLan). After a change there:
 *   node <Matthix.Apps>/tools/icon-system/build.mjs, then node tools/icons.js --from <Matthix.Apps>   (copies the two SVGs into branding/ first)
 *
 * What it writes:
 *   src/MatLan/wwwroot/favicon.svg, img/logo/matlan-favicon.svg        icon-small.svg
 *   src/MatLan/wwwroot/img/logo/matlan-mark.svg                       icon.svg
 *   src/MatLan/wwwroot/img/logo/matlan-maskable.svg, img/icon-maskable.svg   icon-bleed.svg
 *   src/MatLan/wwwroot/img/logo/matlan-mono.svg                       icon-mono.svg
 *   src/MatLan/wwwroot/img/logo/matlan-logo.svg, matlan-logo-dark.svg the word mark (the tile + "MatLan") for light and for dark surfaces
 *   src/MatLan/wwwroot/img/favicon-32.png                             32   icon-small.svg (transparent corners)
 *   src/MatLan/wwwroot/img/icon-192.png, icon-512.png                 tile (transparent corners, manifest purpose "any")
 *   src/MatLan/wwwroot/img/icon-maskable-192.png, icon-maskable-512.png   full bleed, opaque (manifest purpose "maskable")
 *   src/MatLan/wwwroot/img/apple-touch-icon.png                       180  full bleed, opaque (iOS rounds the corners itself)
 *   docs/logo/*                                                       copies of img/logo/* (README)
 *
 * How to run (from the repository root). Needs Node; the PNGs need playwright-core (NOT a dependency of the repository: install it once
 * into a directory outside the repo and point NODE_PATH at its node_modules) and Playwright's headless shell
 * (npx playwright-core install chromium-headless-shell).
 *   Git Bash:    NODE_PATH=<dir>/node_modules node tools/icons.js [--from <Matthix.Apps>] [--svg-only]
 *   PowerShell:  $env:NODE_PATH="<dir>\node_modules"; node tools/icons.js
 * NEVER the installed Edge or Chrome (channel msedge/chrome): on Windows each start of them with a fresh profile checks for a blank account
 * password by signing in without one, which counts as a failed logon (ten lock the account). This script only ever starts the headless shell.
 */
'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');

const root = path.resolve(__dirname, '..');
const branding = path.join(root, 'branding');
const web = path.join(root, 'src', 'MatLan', 'wwwroot');
const img = path.join(web, 'img');
const logo = path.join(img, 'logo');
const docsLogo = path.join(root, 'docs', 'logo');

// The word mark: "Mat" in the text colour, "Lan" in the accent (light) or the link colour of dark mode (dark).
const WORDMARK = {
  light: { text: '#18201A', accent: '#418251' },
  dark: { text: '#F1F6F2', accent: '#93D3A3' },
};
const FONT = "-apple-system,BlinkMacSystemFont,'Segoe UI','Helvetica Neue',Arial,sans-serif";

const args = process.argv.slice(2);
const option = (name) => {
  const i = args.indexOf(name);
  return i >= 0 ? args[i + 1] : null;
};

const read = (file) => fs.readFileSync(file, 'utf8');
const write = (file, text) => {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, text);
  console.log('wrote ' + path.relative(root, file));
};

// 1. Optionally take the two SVGs of the icon system from the catalog.
const from = option('--from');
if (from) {
  const icons = path.join(path.resolve(from), 'proposals', 'icon-system', 'icons');
  for (const [name, target] of [['Matlan.svg', 'icon.svg'], ['Matlan-bleed.svg', 'icon-bleed.svg']]) {
    const source = path.join(icons, name);
    if (!fs.existsSync(source)) {
      console.error(`missing ${source} (run node tools/icon-system/build.mjs in the catalog first)`);
      process.exit(1);
    }
    write(path.join(branding, target), read(source));
  }
}

const tile = read(path.join(branding, 'icon.svg'));
const bleed = read(path.join(branding, 'icon-bleed.svg'));
const small = read(path.join(branding, 'icon-small.svg'));
const mono = read(path.join(branding, 'icon-mono.svg'));

// The drawing inside the <svg> of the tile (defs, tile, motif), without the comment.
function inner(svg) {
  const open = svg.indexOf('>', svg.indexOf('<svg')) + 1;
  return svg.slice(open, svg.lastIndexOf('</svg>')).replace(/<!--[^]*?-->/g, '').trim();
}

// The word mark: the tile (cropped to its 224 square) at 36 px, then the name. 126 x 40, like the logos of the other Mat apps
// (they are shown 38-40 px high with width auto).
function wordmark(scheme) {
  const c = WORDMARK[scheme];
  const drawing = inner(tile).split('\n').map((l) => '    ' + l.replace(/^ {2}/, '')).join('\n');
  return `<svg xmlns="http://www.w3.org/2000/svg" width="126" height="40" viewBox="0 0 126 40" role="img" aria-label="MatLan">
  <!-- MatLan word mark for ${scheme} surfaces, made by tools/icons.js from branding/icon.svg – do not edit by hand. -->
  <svg x="2" y="2" width="36" height="36" viewBox="16 16 224 224">
${drawing}
  </svg>
  <text x="46" y="28.5" font-family="${FONT}" font-size="22" font-weight="700" letter-spacing="-0.4" fill="${c.text}">Mat<tspan fill="${c.accent}">Lan</tspan></text>
</svg>
`;
}

// 2. The SVG files of the site and the README.
const svgs = {
  'favicon.svg': small,
  'img/icon-maskable.svg': bleed,
  'img/logo/matlan-favicon.svg': small,
  'img/logo/matlan-mark.svg': tile,
  'img/logo/matlan-maskable.svg': bleed,
  'img/logo/matlan-mono.svg': mono,
  'img/logo/matlan-logo.svg': wordmark('light'),
  'img/logo/matlan-logo-dark.svg': wordmark('dark'),
};
for (const [file, text] of Object.entries(svgs)) {
  write(path.join(web, file), text);
  if (file.startsWith('img/logo/')) write(path.join(docsLogo, path.basename(file)), text);
}

if (args.includes('--svg-only')) process.exit(0);

// 3. The PNGs, rasterised by the headless shell exactly as a browser shows the SVG at that size.
const jobs = [
  { out: 'favicon-32.png', size: 32, svg: small },
  { out: 'icon-192.png', size: 192, svg: tile },
  { out: 'icon-512.png', size: 512, svg: tile },
  { out: 'icon-maskable-192.png', size: 192, svg: bleed, opaque: true },
  { out: 'icon-maskable-512.png', size: 512, svg: bleed, opaque: true },
  { out: 'apple-touch-icon.png', size: 180, svg: bleed, opaque: true },
];

// Playwright's own headless shell: the newest one installed (PLAYWRIGHT_BROWSERS_PATH or the default folder of the platform).
function headlessShell() {
  const roots = [
    process.env.PLAYWRIGHT_BROWSERS_PATH,
    process.platform === 'win32' ? path.join(process.env.LOCALAPPDATA || '', 'ms-playwright') : null,
    process.platform === 'darwin' ? path.join(os.homedir(), 'Library', 'Caches', 'ms-playwright') : null,
    path.join(os.homedir(), '.cache', 'ms-playwright'),
  ].filter((d) => d && fs.existsSync(d));
  const executables = {
    win32: [['chrome-headless-shell-win64', 'chrome-headless-shell.exe'], ['chrome-win', 'headless_shell.exe']],
    darwin: [['chrome-headless-shell-mac-arm64', 'chrome-headless-shell'], ['chrome-headless-shell-mac-x64', 'chrome-headless-shell'], ['chrome-mac', 'headless_shell']],
    linux: [['chrome-headless-shell-linux64', 'chrome-headless-shell'], ['chrome-linux', 'headless_shell']],
  }[process.platform] || [];
  for (const dir of roots) {
    const shells = fs.readdirSync(dir).filter((d) => d.startsWith('chromium_headless_shell-'))
      .sort((a, b) => Number(b.split('-')[1]) - Number(a.split('-')[1]));
    for (const shell of shells) {
      for (const parts of executables) {
        const exe = path.join(dir, shell, ...parts);
        if (fs.existsSync(exe)) return exe;
      }
    }
  }
  return null;
}

const dataUrl = (svg) => 'data:image/svg+xml;base64,' + Buffer.from(svg).toString('base64');
const page = (job) => `<!doctype html><html><head><style>
  html,body{margin:0;padding:0;background:transparent;}
  img{display:block;width:${job.size}px;height:${job.size}px;}
</style></head><body><img src="${dataUrl(job.svg)}" alt=""></body></html>`;

(async () => {
  let chromium;
  try {
    ({ chromium } = require('playwright-core'));
  } catch {
    console.error('playwright-core not found: install it outside the repository and set NODE_PATH (see the head of this file), or run with --svg-only.');
    process.exit(1);
  }
  const executablePath = headlessShell();
  if (!executablePath) {
    console.error("Playwright's headless shell is not installed: npx playwright-core install chromium-headless-shell (never use Edge or Chrome here).");
    process.exit(1);
  }
  const browser = await chromium.launch({ executablePath, headless: true });
  try {
    for (const job of jobs) {
      const tab = await browser.newPage({ viewport: { width: job.size, height: job.size }, deviceScaleFactor: 1 });
      await tab.setContent(page(job), { waitUntil: 'load' });
      await tab.waitForFunction(() => document.images[0].complete && document.images[0].naturalWidth > 0);
      const file = path.join(img, job.out);
      await tab.screenshot({
        path: file,
        omitBackground: !job.opaque, // the tile keeps its transparent corners; the bleed fills every pixel
        clip: { x: 0, y: 0, width: job.size, height: job.size },
      });
      await tab.close();
      console.log('wrote ' + path.relative(root, file) + ' (' + job.size + 'x' + job.size + ')');
    }
  } finally {
    await browser.close();
  }
})().catch((err) => {
  console.error(err);
  process.exit(1);
});

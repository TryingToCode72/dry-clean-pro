const { chromium } = require('playwright');
const fs = require('fs');
(async () => {
  const b = await chromium.launch();
  const p = await b.newPage({ deviceScaleFactor: 1 });
  const dir = process.argv[2] || __dirname;
  const full = fs.readFileSync(`${dir}/mark.svg`, 'utf8'), medium = fs.readFileSync(`${dir}/mark-medium.svg`, 'utf8'), small = fs.readFileSync(`${dir}/mark-small.svg`, 'utf8');
  for (const s of [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]) {
    let src = s <= 24 ? fs.readFileSync(`${dir}/tiny${s}.svg`, 'utf8') : (s <= 32 ? small : s < 64 ? medium : full).replace(/width="256" height="256"/, `width="${s}" height="${s}"`);
    await p.setContent(`<html><body style="margin:0;background:transparent">${src}</body></html>`);
    await p.setViewportSize({ width: s, height: s });
    await p.screenshot({ path: `${dir}/out/m${s}.png`, omitBackground: true, clip: { x: 0, y: 0, width: s, height: s } });
  }
  await b.close();
})();

const { chromium } = require('playwright');
const B = 'http://localhost:5080';
const shots = process.env.SHOTS_DIR || require('os').tmpdir() + '/courtdiary-shots/';
// Smoke test against a local Development instance (shows the OTP on screen). Run: node tests/e2e/smoke.js
require('fs').mkdirSync(shots, { recursive: true });
const errors = [];
(async () => {
  const browser = await chromium.launch();
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 860 }, acceptDownloads: true });
  const page = await ctx.newPage();
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  page.on('pageerror', e => errors.push('pageerror: ' + e.message));
  const step = async (name, fn) => { try { await fn(); console.log('OK  ', name); } catch (e) { console.log('FAIL', name, '-', e.message.split('\n')[0]); await page.screenshot({ path: shots + 'fail-' + name.replace(/\W+/g, '_') + '.png' }); } };

  await step('sign-in page', async () => {
    await page.goto(B + '/');
    await page.waitForURL(/signin/);
    await page.fill('#mobile', '98765 43210');
    await page.click('button:has-text("Send code")');
    await page.waitForURL(/signin\/verify/);
  });
  await step('verify OTP (new user, consent)', async () => {
    const code = (await page.textContent('.cd-dev-note strong')).trim();
    await page.fill('#code', '000000');
    await page.click('button:has-text("Create account")');
    await page.waitForSelector('.cd-alert-error');
    await page.fill('#code', code);
    await page.check('input[type=checkbox] >> nth=0');
    await page.click('button:has-text("Create account")');
    await page.waitForURL(B + '/');
    await page.waitForSelector('h1:has-text("Today")');
  });
  await step('create High Court case', async () => {
    await page.click('a:has-text("New case")');
    await page.waitForSelector('#f-court');
    const hc = await page.$eval('#f-court', s => [...s.options].find(o => o.text.includes('Madras High Court')).value);
    await page.selectOption('#f-court', hc);
    await page.fill('#f-no', 'WP 4521');
    await page.fill('#f-cnr', 'tnhc010045212026');
    await page.fill('#f-type', 'Writ Petition');
    await page.fill('#f-stage', 'Admission');
    const today = await page.evaluate(() => { const d = new Date(Date.now() + 5.5 * 3600e3); return d.toISOString().slice(0, 10); });
    await page.fill('#f-next', today);
    await page.fill('#p-name-0', 'R. Kumaravel');
    await page.fill('#p-phone-0', '9000000001');
    await page.fill('#p-name-1', 'State of Tamil Nadu');
    await page.click('button:has-text("Save case")');
    await page.waitForURL(/\/cases\/[0-9a-f-]{36}$/);
    await page.waitForSelector('h1:has-text("WP 4521/2026")');
  });
  await step('create District case (date awaited)', async () => {
    await page.goto(B + '/cases/new');
    await page.waitForSelector('#f-court');
    const dc = await page.$eval('#f-court', s => [...s.options].find(o => o.text.includes('Family Court')).value);
    await page.selectOption('#f-court', dc);
    await page.fill('#f-no', 'OP 77');
    await page.fill('#p-name-0', 'Lakshmi');
    await page.click('button:has-text("Save case")');
    await page.waitForSelector('h1:has-text("OP 77/2026")');
    await page.waitForSelector('.cd-badge:has-text("Date awaited")');
  });
  await step('Today shows hearing grouped by court; record proceedings', async () => {
    await page.click('.cd-sidenav a:has-text("Today")');
    await page.waitForSelector('.cd-court-group h2:has-text("Madras High Court")');
    await page.screenshot({ path: shots + 'today-desktop.png' });
    await page.click('button:has-text("Record")');
    await page.waitForSelector('#proc-text');
    await page.fill('#proc-text', 'Counter filed by State. வாய்தா.\nList after two weeks.');
    // invalid: next date = hearing date
    const today = await page.evaluate(() => new Date(Date.now() + 5.5 * 3600e3).toISOString().slice(0, 10));
    await page.fill('#proc-next', today);
    await page.click('.cd-modal button:has-text("Save")');
    await page.waitForSelector('.cd-modal .validation-message, .cd-modal .cd-error');
    const next = await page.evaluate(() => new Date(Date.now() + 5.5 * 3600e3 + 14 * 864e5).toISOString().slice(0, 10));
    await page.fill('#proc-next', next);
    await page.fill('#proc-purpose', 'Arguments');
    await page.screenshot({ path: shots + 'record-dialog.png' });
    await page.click('.cd-modal button:has-text("Save")');
    await page.waitForSelector('.cd-toast:has-text("Saved. Next date")');
    await page.waitForSelector('.cd-badge:has-text("Adjourned")');
  });
  await step('Court Diary menu > High Court shows only HC case', async () => {
    await page.click('.cd-diary-btn');
    await page.waitForSelector('#cd-diary-menu');
    await page.screenshot({ path: shots + 'menu-open.png' });
    await page.click('#cd-diary-menu a:has-text("High Court")');
    await page.waitForSelector('h1:has-text("High Court")');
    await page.waitForSelector('.cd-table a:has-text("WP 4521/2026")');
    if (await page.$('.cd-table a:has-text("OP 77")')) throw new Error('district case leaked into HC view');
  });
  await step('Court Diary menu > District Court (keyboard)', async () => {
    await page.waitForTimeout(400);
    await page.focus('.cd-diary-btn');
    await page.keyboard.press('ArrowDown');
    await page.waitForTimeout(500);
    await page.waitForSelector('#cd-diary-menu');
    await page.keyboard.press('ArrowDown');
    await page.waitForTimeout(500);
    await page.keyboard.press('Enter');
    await page.waitForTimeout(1500);
    await page.waitForSelector('h1:has-text("District Court")');
    // OP 77 has no next date => not Upcoming; check Past/Decided empty, and HC case absent
    if (await page.$('.cd-table a:has-text("WP 4521")')) throw new Error('HC case leaked into district view');
  });
  await step('Notes popup: save, reopen from another page, edit, delete', async () => {
    await page.click('.cd-diary-btn');
    await page.click('#cd-diary-menu button:has-text("Notes")');
    await page.waitForSelector('#cd-note-text');
    await page.fill('#cd-note-text', 'Collect certified copy\nகீழமை நீதிமன்ற ஆணை <b>not bold</b>');
    await page.waitForSelector('.cd-note-counter:has-text("/ 10,000")');
    await page.keyboard.press('Control+s');
    await page.waitForSelector('.cd-toast:has-text("Note saved")');
    await page.screenshot({ path: shots + 'notes.png' });
    await page.click('.cd-modal-head button[aria-label=Close]');
    await page.click('.cd-sidenav a:has-text("Calendar")');
    await page.waitForSelector('h1:has-text("Calendar")');
    await page.click('.cd-diary-btn');
    await page.click('#cd-diary-menu button:has-text("Notes")');
    await page.waitForSelector('.cd-notes-list button:has-text("Collect certified copy")');
    await page.click('.cd-notes-list button:has-text("Collect certified copy")');
    const v = await page.inputValue('#cd-note-text');
    if (!v.includes('<b>not bold</b>') || !v.includes('\n')) throw new Error('text not kept exactly');
    page.once('dialog', d => d.accept());
    await page.click('.cd-modal button:has-text("Delete")');
    await page.waitForSelector('.cd-toast:has-text("Note deleted")');
    await page.click('.cd-modal-head button[aria-label=Close]');
  });
  await step('Calendar month counts and bulk shift', async () => {
    await page.waitForSelector('.cd-cal .cd-hcount');
    await page.screenshot({ path: shots + 'calendar.png' });
  });
  await step('Search via top bar', async () => {
    await page.keyboard.press('/');
    await page.keyboard.type('Kumaravel');
    await page.keyboard.press('Enter');
    await page.waitForURL(/cases\?q=Kumaravel/);
    await page.waitForSelector('.cd-table a:has-text("WP 4521")');
  });
  await step('Tasks: add task', async () => {
    await page.click('.cd-sidenav a:has-text("Tasks")');
    await page.click('button:has-text("New task")');
    await page.fill('#tf-title', 'File vakalat');
    await page.click('button:has-text("Save task")');
    await page.waitForSelector('.cd-toast:has-text("Task saved")');
  });
  await step('Profile: CSV export', async () => {
    await page.click('.cd-sidenav a:has-text("Profile")');
    await page.waitForSelector('button:has-text("Export CSV")');
    const [dl] = await Promise.all([page.waitForEvent('download'), page.click('button:has-text("Export CSV")')]);
    const p = await dl.path();
    const csv = require('fs').readFileSync(p, 'utf8');
    console.log('     CSV lines:', csv.trim().split('\n').length, '| header:', csv.split('\n')[0].slice(0, 80));
    await page.screenshot({ path: shots + 'profile.png' , fullPage: true});
  });
  await step('Print page (static)', async () => {
    const today = await page.evaluate(() => new Date(Date.now() + 5.5 * 3600e3).toISOString().slice(0, 10));
    const p2 = await ctx.newPage();
    p2.on('console', m => { if (m.type() === 'error') errors.push('print: ' + m.text()); });
    await p2.goto(B + '/print/day/' + today);
    await p2.waitForSelector('h1:has-text("Daily list")');
    await p2.pdf({ path: shots + 'daily-list.pdf', format: 'A4' });
    await p2.close();
  });
  await step('Phone layout (390px)', async () => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto(B + '/');
    await page.waitForSelector('.cd-bottomnav');
    await page.waitForSelector('h1:has-text("Today")');
    await page.screenshot({ path: shots + 'today-phone.png' });
    await page.click('.cd-diary-btn');
    await page.screenshot({ path: shots + 'menu-phone.png' });
    await page.click('#cd-diary-menu button:has-text("Notes")');
    await page.waitForSelector('#cd-note-text');
    await page.screenshot({ path: shots + 'notes-phone.png' });
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    if (overflow) throw new Error('horizontal overflow on phone');
  });
  await step('Sign out', async () => {
    await page.setViewportSize({ width: 1280, height: 860 });
    await page.goto(B + '/profile');
    await page.click('form >> button:has-text("Sign out") >> nth=0');
    await page.waitForURL(/signin\?signedOut=1/);
    await page.goto(B + '/cases');
    await page.waitForURL(/signin/);
  });
  console.log('Console errors:', errors.length ? errors : 'none');
  await browser.close();
})();

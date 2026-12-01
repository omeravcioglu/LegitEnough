// Rewrites applied by build_source.js. Keyed by file suffix + the literal exactly as lexed
// (interpolation holes appear as {0}, {1}...). Optional `line` pins one occurrence.
//
//   drop: why      not translated (ids, debug, logic, or replaced by a full sentence in extras.js)
//   en:            the English template the game will look up (named placeholders, ICU)
//   vars / note / max / tags / ctx (homonym key) / context (overrides the call-site guess)
'use strict';
const O = [];
function ov(f, t, en, opt = {}) { O.push({ f, t, en, ...opt }); }
function drop(f, t, why, opt = {}) { O.push({ f, t, drop: why, ...opt }); }

const MONEY = { money: 'an amount of money, already formatted (e.g. $450)' };
const COUNTRY = { country: 'a country (term; use any of its forms: {country}, {country.the}, {country.acc}, {country.of}, {country.in}, {country.to}, {country.adj})' };
const CITY = { city: 'a destination city name (term, already in your language)' };
const NAME = { name: 'a person\'s first name in Latin letters (e.g. Samir); never translated' };
const TIME = { time: 'a clock time, e.g. 14:30' };
const DAY = { day: 'a day number of the campaign (1, 2, 3...)' };
const ORDER = { order: 'an order number (e.g. 3)' };
const N = { n: 'a whole number' };
const PCT = { pct: 'a whole number; the template carries the % sign so you can place it' };
const COLOR = { color: 'a backdrop colour label in capitals (WHITE, LIGHT GRAY, BLUE, RED), already translated' };
const WHEN = { when: 'Today / Tomorrow / Yesterday / in 3 days / 2 days ago (capitalised form)' };
const WHEN_LC = { when_lc: 'today / tomorrow / yesterday / in 3 days / 2 days ago (mid-sentence form)' };
const GENDER = { gender: 'male or female (the person being talked about)' };
const DIR_LR = { dir: 'LEFT or RIGHT in capitals, already translated (direction to drag)' };
const DIR_UD = { dir: 'UP or DOWN in capitals, already translated (direction to drag)' };
const RANGE = { range: 'a head-size range such as 60-70%, already formatted' };
const SENT = 'Joined to the neighbouring sentences by the game (with a space; no space in Chinese/Japanese). Translate as one sentence.';

// ------------------------------------------------------------------ Achievements UI
ov('AchievementsView.cs', 'DEMO {0} / {1}', 'DEMO {got} / {total}', { vars: { got: 'achievements unlocked', total: 'achievements in the demo' } });
ov('AchievementsView.cs', '{0} more in the full game', '{n} more in the full game', { vars: N, note: 'Achievement count still to earn in the full game.' });
ov('AchievementsView.cs', '  ·  {0} earned for it', '{n} earned for it', { vars: N, note: 'Follows the previous line after a " · " separator: achievements earned in the demo that carry over to the full game.' });
drop('AchievementsView.cs', 'N0', 'number format');
drop('AchievementService.cs', '[dev] achievements reset (', 'dev key'); drop('AchievementService.cs', '[dev] achievement ', 'dev key');
drop('AchievementService.cs', '[dev] nothing left to earn', 'dev key'); drop('AchievementService.cs', 'demo', 'dev key'); drop('AchievementService.cs', 'full', 'dev key');

// ------------------------------------------------------------------ GameRoot toasts
ov('GameRoot.cs', 'Bought: ', 'Bought: {item}', { vars: { item: 'what was bought: an equipment name, "{country} update" or "Printer repair"' } });
ov('GameRoot.cs', 'Order #{0} cancelled ({1}).', 'Order #{order} cancelled ({reason}).', { vars: { ...ORDER, reason: 'why, already translated: walked out / refused the document / gave up / shop gave up' } });
drop('GameRoot.cs', ' is in the full game.', 'logic: becomes a flag; sentences are in extras');
drop('GameRoot.cs', 'Wishlist', 'logic');
drop('GameRoot.cs', ' Wishlist us on Steam!', 'moved to extras as a full sentence');
drop('GameRoot.cs', 'DemoBoot', 'stylesheet name'); drop('GameRoot.cs', 'DemoLocks', 'stylesheet name');
drop('GameRoot.cs', 'DemoTutorial', 'stylesheet name'); drop('GameRoot.cs', 'Achievements', 'stylesheet name');
drop('GameRoot.cs', 'Crop', 'stylesheet name');
drop('GameRoot.cs', 'LegitEnough UI', 'object name'); drop('GameRoot.cs', 'LEGIT ENOUGH', 'object name');
drop('GameRoot.cs', 'LegitEnough.PlayFullGameInEditor', 'EditorPrefs key');
drop('GameRoot.cs', 'save & quit', 'autosave log tag');
drop('GameRoot.cs', '[dev] walk-in customer', 'dev key'); drop('GameRoot.cs', '[dev] +30 minutes', 'dev key');

// ------------------------------------------------------------------ Computer
drop('ComputerView.cs', 'X', 'close-button glyph');
ov('ComputerView.cs', 'OFFICIAL-ISH OS', 'OFFICIAL-ISH OS', { note: 'In-world operating system brand. Keep OFFICIAL-ISH in English everywhere.' });
ov('ComputerView.cs', 'OFFICIAL-ISH 98', 'OFFICIAL-ISH 98', { note: 'In-world brand (the document editor app). Keep in English.' });
ov('ComputerView.cs', 'MESSAGES ({0})', 'MESSAGES ({n})', { vars: N, note: 'Nav tab: unread count in brackets.' });
ov('ComputerView.cs', 'PRINTER: printing #{0} ({1}%)', 'PRINTER: printing #{order} ({pct}%)', { vars: { ...ORDER, ...PCT } });
ov('ComputerView.cs', ', {0} queued', ', {n} queued', { vars: N, note: 'Appended to "PRINTER: printing #3 (40%)" when more pages wait.' });
ov('ComputerView.cs', 'PRINTER: {0} page(s) in the tray', 'PRINTER: {n, plural, one {# page} other {# pages}} in the tray', { vars: N });
ov('ComputerView.cs', ' (waiting)', '{time} (waiting)', { vars: { time: 'a day word plus clock time, e.g. "Today 16:00"' }, note: 'Orders table, DUE column: the client waits in the shop.' });
ov('ComputerView.cs', ' (pickup)', '{time} (pickup)', { vars: { time: 'a day word plus clock time, e.g. "Tomorrow 10:00"' }, note: 'Orders table, DUE column: the client comes back to collect.' });
ov('ComputerView.cs', 'LATE - ', 'LATE - {due}', { vars: { due: 'the DUE text, e.g. "Today 16:00 (waiting)"' } });
ov('ComputerView.cs', ' URGENT', '{money} URGENT', { vars: MONEY, note: 'Orders table, PRICE column, for a rush job.' });
ov('ComputerView.cs', 'paid ', 'paid {money}', { vars: MONEY, note: 'Delivered orders table.' });
ov('ComputerView.cs', 'day ', 'day {day}', { vars: DAY, note: 'Delivered orders table: when it was delivered.' });
ov('ComputerView.cs', 'Day {0}, {1}', 'Day {day}, {time}', { vars: { ...DAY, ...TIME } });
ov('ComputerView.cs', 'FROM: ', 'FROM: {sender}', { vars: { sender: 'who sent the e-mail (a name, "R." or "Unknown number")' } });
ov('ComputerView.cs', 'Subject: {0}   -   Day {1}, {2}', 'Subject: {subject}   -   Day {day}, {time}', { vars: { subject: 'the e-mail subject, already translated', ...DAY, ...TIME } });
ov('ComputerView.cs', 'PRINT  ({0})', 'PRINT  ({money})', { vars: MONEY, note: 'Button: print the data page; the price of ink and paper in brackets.' });
drop('ComputerView.cs', ' is', 'replaced by full sentences "{country} is in the full game." etc.');
drop('ComputerView.cs', 'Visas are', 'replaced by the full sentence "Visas are in the full game."');
drop('ComputerView.cs', 'These are', 'replaced by the full sentence "These are in the full game."');
drop('ComputerView.cs', ' in the full game. Wishlist us on Steam!', 'replaced by full sentences + "Wishlist us on Steam!"');
drop('ComputerView.cs', ' in the full game.', 'replaced by full sentences');
ov('ComputerView.cs', '{0}: buy the section in the SHOP.', '{country}: buy the section in the SHOP.', { vars: COUNTRY });
ov('ComputerView.cs', '{0} needs {1} reputation.', '{country} needs {n} reputation.', { vars: { ...COUNTRY, ...N }, note: 'Locked editor template: the country\'s section unlocks at that reputation.' });
ov('ComputerView.cs', ' REP', '{n} REP', { vars: N, note: 'Short tag on a locked template: reputation needed. REP = reputation.' });
drop('ComputerView.cs', 'M', 'document code (sex), stays M/F in every language');
drop('ComputerView.cs', 'F', 'document code (sex), stays M/F in every language');
ov('ComputerView.cs', 'Your name on the street: ', 'Your name on the street: {tier}', { vars: { tier: 'reputation tier, e.g. "Word spreading", already translated' } });
ov('ComputerView.cs', 'STATUS: ', 'STATUS: {status}', { vars: { status: 'client status in capitals, already translated (SUCCESS, FAILED, MISSING, RETURNING, UNKNOWN)' } });
ov('ComputerView.cs', 'First visit: day {0}   Last visit: day {1}', 'First visit: day {first}   Last visit: day {last}', { vars: { first: 'day number', last: 'day number' } });
ov('ComputerView.cs', 'Visits: {0}   Jobs: {1}   Total paid: {2}', 'Visits: {visits}   Jobs: {jobs}   Total paid: {money}', { vars: { visits: 'number', jobs: 'number', ...MONEY } });
ov('ComputerView.cs', 'DAY {0}  ·  {1}', 'DAY {day}  ·  {section}', { vars: { ...DAY, section: 'newspaper section in capitals (WORLD, LOCAL, SHOP), already translated' } });
ov('ComputerView.cs', 'Attention on the shop: ', 'Attention on the shop: {heat}', { vars: { heat: 'heat level in capitals, already translated (LOW PROFILE ... EXTREME RISK)' } });
ov('ComputerView.cs', 'NEEDS {0} REP', 'NEEDS {n} REP', { vars: N, note: 'Short status cell. REP = reputation.' });
ov('ComputerView.cs', 'normal', 'normal', { ctx: 'demand', note: 'Border Watch table, DEMAND column: usual demand. Lowercase on purpose (quieter than HIGH).' });
ov('ComputerView.cs', 'HIGH', 'HIGH', { ctx: 'demand', note: 'Border Watch table, DEMAND column: many customers want this country.' });
ov('ComputerView.cs', '    SALE: {0}% OFF EQUIPMENT', 'SALE: {pct}% OFF EQUIPMENT', { vars: PCT });
ov('ComputerView.cs', '    SALE ON EQUIPMENT', 'SALE ON EQUIPMENT');
ov('ComputerView.cs', 'Cash: ', 'Cash: {money}', { vars: MONEY });
ov('ComputerView.cs', '{0}  (tier {1})', '{country|upper}  (tier {n})', { vars: { ...COUNTRY, n: 'tier number 1-3 (how hard the country is)' } });
ov('ComputerView.cs', '{0} jobs are in the full game.', '{country.adj} jobs are in the full game.', { vars: COUNTRY });
ov('ComputerView.cs', 'REPAIR ', 'REPAIR {money}', { vars: MONEY, note: 'Button: pay to repair the printer.' });
ov('ComputerView.cs', 'Next: {0} - {1}', 'Next: {item} - {blurb}', { vars: { item: 'equipment name', blurb: 'its one-line description, already translated' } });
ov('ComputerView.cs', 'On sale. Usually {0}.', 'On sale. Usually {money}.', { vars: MONEY });
ov('ComputerView.cs', 'BUY ', 'BUY {money}', { vars: MONEY, note: 'Button with the price.' });
ov('ComputerView.cs', '{0} - rules changed (day {1})', '{country|upper} - rules changed (day {day})', { vars: { ...COUNTRY, ...DAY } });
ov('ComputerView.cs', 'UPDATE ', 'UPDATE {money}', { vars: MONEY, note: 'Button: buy the handbook update; price.' });
ov('ComputerView.cs', 'Customers are asking. Base price around {0}.', 'Customers are asking. Base price around {money}.', { vars: MONEY });
ov('ComputerView.cs', 'No {0} clients booked in the demo. Buy it to read the rules.', 'No {country.adj} clients booked in the demo. Buy it to read the rules.', { vars: COUNTRY });
ov('ComputerView.cs', 'THEN: {0}', 'THEN: {item}', { vars: { item: 'equipment name' }, note: 'The upgrade after the next one (locked in the demo).' });

// ------------------------------------------------------------------ Day views
ov('DayViews.cs', 'DAY {0}', 'DAY {day}', { vars: DAY, note: 'Big heading on the day-start card.' });
ov('DayViews.cs', 'DEMO  ·  DAY {0} OF {1}', 'DEMO  ·  DAY {day} OF {last}', { vars: { ...DAY, last: 'last day of the demo (2)' } });
ov('DayViews.cs', '✉  {0} unread message{1} on the computer', '{n, plural, one {# unread message} other {# unread messages}} on the computer', { vars: N, note: 'The game draws an envelope icon before it.' });
ov('DayViews.cs', '⏰  {0} order{1} due today', '{n, plural, one {# order} other {# orders}} due today', { vars: N, note: 'The game draws an alarm-clock icon before it.' });
ov('DayViews.cs', ' ({0} pickup{1})', '({n, plural, one {# pickup} other {# pickups}})', { vars: N, note: 'Appended to "3 orders due today": how many of them are collected by the client later.' });
ov('DayViews.cs', 'Cash: {0}', 'Cash: {money}', { vars: MONEY });
ov('DayViews.cs', '✉  {0} made it.', '{name} made it.', { vars: NAME, note: 'News from a past client: got through the border. The game draws an envelope icon before it.' });
ov('DayViews.cs', '✉  {0} was caught.', '{name} was caught.', { vars: NAME, note: 'News from a past client: caught at the border.' });
ov('DayViews.cs', '✉  Nobody has heard from {0}.', 'Nobody has heard from {name}.', { vars: NAME });
ov('DayViews.cs', '   Reputation {0}{1}', 'Reputation {delta}', { vars: { delta: 'a signed number such as +3 or -2' } });
ov('DayViews.cs', 'DAY {0}  -  {1}', 'DAY {day}  -  {date}', { vars: { ...DAY, date: 'the full date, e.g. "Monday, 6 October 2008", formatted by the game' } });
for (const k of ['Rent', 'Utilities', 'Supplies', 'Equipment', 'Handbook']) drop('DayViews.cs', k, 'ledger key (logic); the display text is the right-hand string', { line: 144 + ['Rent', 'Utilities', 'Supplies', 'Equipment', 'Handbook'].indexOf(k) });

// ------------------------------------------------------------------ Demo end
drop('DemoEndView.cs', 'That\'s the demo: two days behind the counter. In the full game the shop stays open, ', 'merged in extras');
drop('DemoEndView.cs', 'the borders keep changing and word of your work keeps spreading.', 'merged in extras');
drop('DemoEndView.cs', 'McHunter Studio   ·   LEGIT ENOUGH   ·   v', 'brand and version');
drop('DemoEndView.cs', ' DEMO', 'version tag');
drop('DemoEndView.cs', ' made it: ', 'rebuilt in extras'); drop('DemoEndView.cs', ' was caught: ', 'rebuilt in extras');
drop('DemoEndView.cs', 'About ', 'rebuilt in extras');
drop('DemoEndView.cs', ' hasn\'t written yet. The story continues in the full game.', 'rebuilt in extras');
drop('DemoEndView.cs', ' haven\'t written yet. Their stories continue in the full game.', 'rebuilt in extras');
drop('DemoEndView.cs', ' and ', 'list join, in extras');
drop('DemoEndView.cs', 'Waiting for you: ', 'rebuilt in extras');
ov('DemoEndView.cs', 'You unlocked {0} of {1} demo achievements.', 'You unlocked {got} of {total} demo achievements.', { vars: { got: 'number', total: 'number' } });
ov('DemoEndView.cs', ' {0} more {1} waiting in the full game.', '{n, plural, one {# more is waiting in the full game.} other {# more are waiting in the full game.}}', { vars: N, note: 'Follows "You unlocked 5 of 12 demo achievements." as its own sentence: achievements earned in the demo that the full game will award.' });

// ------------------------------------------------------------------ Title
drop('TitleView.cs', 'McHunter Studio', 'studio name');
drop('TitleView.cs', ' · DEMO', 'version tag');
ov('TitleView.cs', 'We drew every pixel, every customer and both fonts (Legit Pixel, Legit Stamp) in code, and synthesized every sound.', 'We drew every pixel, every customer and both fonts (Legit Pixel, Legit Stamp) in code, and synthesized every sound.', { note: 'Credits. Chinese, Japanese and Korean add the next credits line about Fusion Pixel Font.' });

// ------------------------------------------------------------------ Papers
ov('DataPageView.cs', 'PASSPORT  /  ', 'PASSPORT  /  {country|upper}', { vars: COUNTRY, note: 'Header on the passport data page preview.' });
drop('HandbookView.cs', 'VISAS', 'tab id', { line: 15 });
drop('HandbookView.cs', 'BASICS', 'tab id', { line: 44 });
drop('HandbookView.cs', 'BASICS', 'tab id', { line: 79 });
drop('HandbookView.cs', 'BASICS', 'tab id', { line: 158 });
ov('HandbookView.cs', 'BASICS', 'BASICS', { line: 52, note: 'Handbook tab: the general how-to pages.' });
drop('HandbookView.cs', ' is', 'replaced by "{country} is in the full game."');
drop('HandbookView.cs', 'Visas are', 'replaced by "Visas are in the full game."');
ov('HandbookView.cs', 'BUY {0}', 'BUY {money}', { vars: MONEY });
ov('HandbookView.cs', 'NEEDS {0} REP', 'NEEDS {n} REP', { vars: N });
ov('HandbookView.cs', '{0} jobs are in the full game, with all ten countries, visas and the top-of-the-line kit.', '{country.adj} jobs are in the full game, with all ten countries, visas and the top-of-the-line kit.', { vars: COUNTRY });
ov('HandbookView.cs', 'Section not purchased. Buy it in the computer\'s SHOP ({0}) to take {1} jobs.', 'Section not purchased. Buy it in the computer\'s SHOP ({money}) to take {country.adj} jobs.', { vars: { ...MONEY, ...COUNTRY } });
ov('HandbookView.cs', 'Nobody\'s asking for this one yet. It opens at reputation {0}.', 'Nobody\'s asking for this one yet. It opens at reputation {n}.', { vars: N });
ov('HandbookView.cs', 'Section not purchased. Click the COMPUTER, then SHOP: it\'s {0}. Then you can take {1} jobs.', 'Section not purchased. Click the COMPUTER, then SHOP: it\'s {money}. Then you can take {country.adj} jobs.', { vars: { ...MONEY, ...COUNTRY } });
ov('HandbookView.cs', 'Section not purchased ({0} in the computer\'s SHOP). No {1} clients are booked in the demo; buy it to read the rules anyway.', 'Section not purchased ({money} in the computer\'s SHOP). No {country.adj} clients are booked in the demo; buy it to read the rules anyway.', { vars: { ...MONEY, ...COUNTRY } });
ov('HandbookView.cs', 'OUTDATED! {0} changed its rules on day {1}. Click the COMPUTER, then SHOP: the update is {2}.', 'OUTDATED! {country.the|cap} changed its rules on day {day}. Click the COMPUTER, then SHOP: the update is {money}.', { vars: { ...COUNTRY, ...DAY, ...MONEY } });
ov('HandbookView.cs', 'All ten, adding ', 'All ten, adding {names}.', { vars: { names: 'a list of country names joined by the game ("Japan, South Korea and Iran")' } });
drop('HandbookView.cs', ' and ', 'list join, in extras');
ov('HandbookView.cs', 'CHIN {0} - {1}', 'CHIN {min} - {max}', { vars: { min: 'a percentage incl. the % sign', max: 'a percentage incl. the % sign' }, note: 'Label on the head-size diagram.' });

ov('Papers.cs', 'Order #{0}', 'Order #{order}', { vars: ORDER });
ov('Papers.cs', 'Agreed: {0}', 'Agreed: {money}', { vars: MONEY });
ov('Papers.cs', '   URGENT', 'URGENT', { note: 'Tag after the agreed price on the client sheet (rush job).' });
ov('Papers.cs', 'Due: {0} {1} (waiting in the shop)', 'Due: {when} {time} (waiting in the shop)', { vars: { ...WHEN, ...TIME } });
ov('Papers.cs', 'Pickup: {0} at {1}', 'Pickup: {when} at {time}', { vars: { ...WHEN, ...TIME } });
ov('Papers.cs', 'PRINTED DATA PAGE  -  ORDER #{0}', 'PRINTED DATA PAGE  -  ORDER #{order}', { vars: ORDER });
ov('Papers.cs', 'Check it before it goes into a booklet. A booklet costs ', 'Check it before it goes into a booklet. A booklet costs {money}.', { vars: MONEY });
ov('PassportView.cs', '{0} PAGES', '{n} PAGES', { vars: { n: 'page count (32, 48 or 64)' } });
ov('PassportView.cs', 'Cover: {0}', 'Cover: {color}', { vars: { color: 'cover colour in capitals, already translated (DARK RED, NAVY...)' } });
ov('PassportView.cs', 'Order #{0} for {1}', 'Order #{order} for {name}', { vars: { ...ORDER, name: 'the client\'s full name in Latin letters' } });
ov('PassportView.cs', 'Order #{0}', 'Order #{order}', { vars: ORDER });
ov('PassportView.cs', '  -  bound {0} {1}', '{who}  -  bound {when_lc} {time}', { vars: { who: '"Order #3 for Samir Haddad"', ...WHEN_LC, ...TIME } });
ov('PassportView.cs', 'HAND TO {0}', 'HAND TO {name|upper}', { vars: NAME, note: 'Button: give the booklet to the customer.' });

// ------------------------------------------------------------------ Camera / review
ov('CameraView.cs', 'CAMERA  -  {0}', 'CAMERA  -  {camera}', { vars: { camera: 'camera model name, e.g. Snapmatic 2.1MP' } });
ov('CameraView.cs', '{0}  -  {1} passport', '{name}  -  {item.bare}', { vars: { name: 'client full name (Latin letters)', item: 'the document being made (term), e.g. {item.bare} = "French passport"' } });
ov('CameraView.cs', '● LIVE   {0}x', '● LIVE   {zoom}x', { vars: { zoom: 'zoom factor such as 1.25' } });
ov('CameraView.cs', 'BACKDROP: {0}', 'BACKDROP: {color}', { vars: COLOR });
ov('CameraView.cs', 'sunglasses', 'sunglasses', { note: 'Item in the "ON THE SIDE TABLE:" list (things the customer took off). Lowercase.' });
ov('CameraView.cs', 'glasses', 'glasses', { note: 'Item in the "ON THE SIDE TABLE:" list. Lowercase.' });
ov('CameraView.cs', 'ON THE SIDE TABLE: ', 'ON THE SIDE TABLE: {items}', { vars: { items: 'list of removed things (glasses, cap...), joined by the game' } });
ov('CameraView.cs', '+{0} older. ', '+{n} older.', { vars: N, note: 'Kept-photos strip: more photos than shown. ' + SENT });

ov('ReviewView.cs', '{0} - HEAD {1}', '{who} - HEAD {range}', { vars: { who: 'the country name in capitals, or THIS JOB', ...RANGE } });
ov('ReviewView.cs', '{0} - RULE UNKNOWN', '{who} - RULE UNKNOWN', { vars: { who: 'the country name in capitals, or THIS JOB' } });
ov('ReviewView.cs', 'no {0} section in the handbook', 'no {country} section in the handbook', { vars: COUNTRY });
ov('ReviewView.cs', 'HEAD SIZE {0}%', 'HEAD SIZE {pct}%', { vars: PCT });
ov('ReviewView.cs', '{0}  ·  {1}: RULE UNKNOWN', '{head}  ·  {who}: RULE UNKNOWN', { vars: { head: '"HEAD SIZE 64%"', who: 'country name in capitals, or THE RULE' } });
ov('ReviewView.cs', ' - too small: drag a corner IN', ' - too small: drag a corner IN', { note: 'Suffix appended to the head-size line. Keep the leading " - ".' });
ov('ReviewView.cs', ' - too big: drag a corner OUT', ' - too big: drag a corner OUT', { note: 'Suffix appended to the head-size line. Keep the leading " - ".' });
ov('ReviewView.cs', '{0}  ·  {1} NEEDS {2}{3}', '{head}  ·  {who} NEEDS {range}{verdict}', { vars: { head: '"HEAD SIZE 64%"', who: 'country name in capitals, or THE RULE', ...RANGE, verdict: 'empty, or the " - too small: drag a corner IN" suffix' } });
ov('ReviewView.cs', '{0}% {1} the line', '{pct}% {side, select, above {above} other {below}} the line', { vars: { ...PCT, side: 'above or below (the dashed TOP OF HEAD line)' } });
ov('ReviewView.cs', 'TOP OF HEAD: close enough ({0})', 'TOP OF HEAD: close enough ({offset})', { vars: { offset: '"3% above the line"' } });
ov('ReviewView.cs', 'Head {0}% ({1} {2})', 'Head {pct}% ({who} {range})', { vars: { ...PCT, who: 'country name in capitals, or THE RULE', ...RANGE } });
ov('ReviewView.cs', 'Head {0}% ({1} rule unknown)', 'Head {pct}% ({who} rule unknown)', { vars: { ...PCT, who: 'country name in capitals, or THE RULE' } });
ov('ReviewView.cs', ' · CHIN CUT OFF', 'CHIN CUT OFF', { line: 121, ctx: 'list', note: 'Appended to the photo summary after a " · " separator.' });
ov('ReviewView.cs', ' · low resolution', 'low resolution', { note: 'Appended to the photo summary after a " · " separator.' });
ov('ReviewView.cs', 'NOT CROPPED, and the head is already too big: {0}. Zoom out and RETAKE.', 'NOT CROPPED, and the head is already too big: {detail}. Zoom out and RETAKE.', { vars: { detail: 'the head-size summary, e.g. "Head 82% (FRANCE 60-70%): too big"' } });
ov('ReviewView.cs', 'NOT CROPPED, but the whole frame fits: ', 'NOT CROPPED, but the whole frame fits: {detail}', { vars: { detail: 'the framing summary that follows' } });
ov('ReviewView.cs', 'CHIN {0}-{1}', 'CHIN {min}-{max}', { vars: { min: 'percentage incl. % sign', max: 'percentage incl. % sign' }, note: 'Small tag next to the red chin band on the crop screen. Keep it short.' });

// ------------------------------------------------------------------ Pixel art
const ART = (px, font, extra) => ({ max: { px, font }, tags: ['art'], note: `Painted into the pixel art with the ${font} pixel font; at most ${px} px wide (the English is the reference). ${extra || ''}`.trim() });
ov('RoomArt.cs', 'OCT', 'OCT', { ...ART(15, 'tiny'), note: 'Default month on the wall calendar (code fills the real one). 3-letter abbreviation in capitals.' });
ov('RoomArt.cs', 'MON', 'MON', { ...ART(15, 'tiny'), note: 'Default weekday on the wall calendar (code fills the real one).' });
ov('RoomArt.cs', 'SMILE!', 'SMILE!', ART(34, 'body', 'Poster on the shop wall, line 1 of a joke: "SMILE! / JUST NOT / IN YOUR / PASSPORT".'));
ov('RoomArt.cs', 'JUST NOT', 'JUST NOT', ART(34, 'tiny', 'Poster joke line 2 (see SMILE!).'));
ov('RoomArt.cs', 'IN YOUR', 'IN YOUR', ART(34, 'tiny', 'Poster joke line 3.'));
ov('RoomArt.cs', 'PASSPORT', 'PASSPORT', { ...ART(34, 'tiny', 'Poster joke line 4.'), ctx: 'poster' });
ov('RoomArt.cs', 'PHOTO', 'PHOTO', { ...ART(40, 'stamp', 'Shop sign over the photo corner (tier 1).'), ctx: 'sign' });
ov('RoomArt.cs', 'PHOTOS', 'PHOTOS', { ...ART(40, 'body', 'Shop sign over the photo corner (tier 2+).'), ctx: 'sign' });
ov('RoomArt.cs', 'PASSPORT PHOTOS', 'PASSPORT PHOTOS', ART(60, 'tiny', 'Window lettering, seen mirrored from inside the shop.'));
ov('RoomArt.cs', 'OPEN', 'OPEN', { ...ART(30, 'body', 'Neon / door sign.'), ctx: 'sign' });
ov('RoomArt.cs', 'CLOSED', 'CLOSED', { ...ART(30, 'body', 'Door sign.'), ctx: 'sign' });
ov('RoomArt.cs', 'NO REFUNDS', 'NO REFUNDS', ART(40, 'tiny', 'Small sign on the counter.'));
ov('RoomArt.cs', 'SHEETS', 'SHEETS', ART(28, 'tiny', 'Masking-tape label on a desk tray (client sheets).'));
ov('RoomArt.cs', 'BOOKLETS', 'BOOKLETS', ART(32, 'tiny', 'Masking-tape label on a desk tray (bound passports).'));
ov('RoomArt.cs', 'BEIGE 98', 'BEIGE 98', ART(32, 'tiny', 'Brand badge on the old computer. Usually kept as is.'));
ov('RoomArt.cs', 'MSG', 'MSG', ART(12, 'tiny', 'Tiny badge on the monitor: unread messages.'));
ov('RoomArt.cs', 'HANDBOOK', 'HANDBOOK', { ...ART(32, 'tiny', 'Label on the binder spine.'), ctx: 'binder' });
ov('RoomArt.cs', 'RULES', 'RULES', ART(24, 'tiny', 'Second line on the binder spine.'));
ov('RoomArt.cs', 'HIT IT', 'HIT IT', ART(22, 'tiny', 'Sticky note on the printer, line 1 of "HIT IT / IF IT / STOPS".'));
ov('RoomArt.cs', 'IF IT', 'IF IT', ART(22, 'tiny', 'Printer sticky note line 2.'));
ov('RoomArt.cs', 'STOPS', 'STOPS', ART(22, 'tiny', 'Printer sticky note line 3.'));
ov('RoomArt.cs', 'BUT', 'BUT', ART(22, 'tiny', 'Second sticky note: "BUT / SOFTLY" (added after the first).'));
ov('RoomArt.cs', 'SOFTLY', 'SOFTLY', ART(26, 'tiny', 'Second sticky note line 2.'));
ov('RoomArt.cs', 'CASH', 'CASH', ART(16, 'tiny', 'Label on the cash box.'));
ov('ShopRenderer.cs', 'OFFICIAL-ISH 98', 'OFFICIAL-ISH 98', { ...ART(46, 'tiny', 'Monitor title bar. In-world brand: keep in English.') });
ov('ShopRenderer.cs', 'OFFICIAL-ISH XP', 'OFFICIAL-ISH XP', ART(46, 'tiny', 'Monitor title bar (tier 2). Keep in English.'));
ov('ShopRenderer.cs', 'OFFICIAL-ISH PRO', 'OFFICIAL-ISH PRO', ART(46, 'tiny', 'Monitor title bar (tier 3). Keep in English.'));
ov('ShopRenderer.cs', '1 NEW MESSAGE', '{n, plural, one {# NEW MESSAGE} other {# NEW MESSAGES}}', { ...ART(46, 'tiny', 'Monitor screen line.'), vars: N });
drop('ShopRenderer.cs', '{0} NEW MESSAGES', 'merged into the plural above');
ov('ShopRenderer.cs', '1 OPEN ORDER', '{n, plural, one {# OPEN ORDER} other {# OPEN ORDERS}}', { ...ART(46, 'tiny', 'Monitor screen line.'), vars: N });
drop('ShopRenderer.cs', '{0} OPEN ORDERS', 'merged into the plural above');
ov('ShopRenderer.cs', 'DAY {0}  {1}', 'DAY {day}  {time}', { ...ART(46, 'tiny', 'Monitor screen line.'), vars: { ...DAY, ...TIME } });
ov('ShopRenderer.cs', 'SLEEP MODE', 'SLEEP MODE', ART(46, 'tiny', 'Monitor screen line.'));
ov('ShopRenderer.cs', 'ORDERS', 'ORDERS', { ...ART(30, 'tiny', 'Title of the small extra monitor next to the tier-3 computer.'), ctx: 'monitor' });
ov('ShopRenderer.cs', '{0} NEW MSG', '{n} NEW MSG', { ...ART(30, 'tiny', 'Small monitor: unread messages.'), vars: N });
ov('ShopRenderer.cs', '{0} OPEN', '{n} OPEN', { ...ART(30, 'tiny', 'Small monitor: open orders.'), vars: N });
ov('ShopRenderer.cs', 'NO POWER', 'NO POWER', ART(46, 'tiny', 'Printer status LCD.'));
ov('ShopRenderer.cs', 'JAM! CLICK', 'JAM! CLICK', ART(46, 'tiny', 'Printer status LCD: paper jam, click the printer.'));
ov('ShopRenderer.cs', 'PRINT {0}%', 'PRINT {pct}%', { ...ART(46, 'tiny', 'Printer status LCD.'), vars: PCT });
ov('ShopRenderer.cs', 'GRINDING', 'GRINDING', ART(46, 'tiny', 'Printer status LCD: needs repair.'));
ov('ShopRenderer.cs', 'TRAY: ', 'TRAY: {n}', { ...ART(46, 'tiny', 'Printer status LCD: pages in the tray.'), vars: N });
ov('ShopRenderer.cs', 'READY', 'READY', { ...ART(46, 'tiny', 'Printer status LCD.'), ctx: 'printer' });
drop('ShopRenderer.cs', 'BASICS', 'tab id');
drop('ShopRenderer.cs', 'GER', 'replaced by the {country.short} term');
drop('ShopRenderer.cs', 'USA', 'replaced by the {country.short} term');
drop('ShopRenderer.cs', 'KOREA', 'replaced by the {country.short} term');
drop('ShopRenderer.cs', 'UAE', 'replaced by the {country.short} term');
drop('UiArt.cs', 'LEGIT', 'logo'); drop('UiArt.cs', 'ENOUGH', 'logo'); drop('UiArt.cs', 'L', 'logo mark'); drop('UiArt.cs', 'E', 'logo mark');
drop('UiArt.cs', 'BASICS', 'tab id');
ov('UiArt.cs', 'READY', 'READY', { ...ART(46, 'tiny', 'Printer icon in the SHOP list.'), ctx: 'printer' });
ov('UiArt.cs', 'OFFICIAL-ISH', 'OFFICIAL-ISH', ART(46, 'tiny', 'Computer icon in the SHOP list. Keep in English.'));
ov('DemoArt.cs', 'FULL GAME', 'FULL GAME', { ...ART(40, 'tiny', 'Rubber stamp on things locked in the demo.'), ctx: 'stamp' });
ov('DemoArt.cs', 'DEMO', 'DEMO', ART(30, 'stamp', 'Rubber stamp on the title logo.'));
ov('AchievementArt.cs', 'MYSTERY', 'MYSTERY', ART(40, 'tiny', 'Printed on the badge of a secret achievement.'));
ov('AchievementArt.cs', 'NEW', 'NEW', ART(14, 'tiny', 'Corner tag on a newly unlocked badge.'));
drop('PixelImage.cs', 'LE pixel image', 'object name');

// ------------------------------------------------------------------ Shop floor
ov('ShopView.cs', 'Client sheet #{0}: {1} ({2}) - click to read', 'Client sheet #{order}: {surname} ({country}) - click to read', { vars: { ...ORDER, surname: 'client surname (Latin letters)', ...COUNTRY } });
ov('ShopView.cs', 'Booklet #{0} ({1}): click to inspect, drag to a customer to hand it over', 'Booklet #{order} ({name}): click to inspect, drag to a customer to hand it over', { vars: { ...ORDER, ...NAME } });
ov('ShopView.cs', 'Printed data page #{0} - click to bind, inspect or shred', 'Printed data page #{order} - click to bind, inspect or shred', { vars: ORDER });
ov('ShopView.cs', '{0} - click to put it in the cash box', '{money} - click to put it in the cash box', { vars: MONEY });
ov('ShopView.cs', '{0} changed its rules: your handbook is OUTDATED. Click the COMPUTER, then SHOP to update it. Then flip the door sign to OPEN.', '{country.the|cap} changed its rules: your handbook is OUTDATED. Click the COMPUTER, then SHOP to update it. Then flip the door sign to OPEN.', { vars: COUNTRY });
ov('ShopView.cs', 'Careful: your {0} handbook is OUTDATED. Click the COMPUTER, then SHOP: the update is {1}. The NEWS says what changed.', 'Careful: your {country} handbook is OUTDATED. Click the COMPUTER, then SHOP: the update is {money}. The NEWS says what changed.', { vars: { ...COUNTRY, ...MONEY }, note: '"your France handbook" = your handbook section for that country.' });
ov('ShopView.cs', 'Rush job, due at {0}. Click the COMPUTER and open OFFICIAL-ISH. Keep the client sheet handy.', 'Rush job, due at {time}. Click the COMPUTER and open OFFICIAL-ISH. Keep the client sheet handy.', { vars: TIME });
ov('ShopView.cs', 'No {0} section, so no {1} jobs. Click the COMPUTER, then SHOP: it\'s {2}. Then you can take this one.', 'No {country} section, so no {country.adj} jobs. Click the COMPUTER, then SHOP: it\'s {money}. Then you can take this one.', { vars: { ...COUNTRY, ...MONEY } });
ov('ShopView.cs', 'No {0} section, so no {1} jobs. All you can do here is say no.', 'No {country} section, so no {country.adj} jobs. All you can do here is say no.', { vars: COUNTRY });
ov('ShopView.cs', 'You switched {0} off in Border Watch (computer, NEWS). Turn it back on and you can take this one.', 'You switched {country.acc} off in Border Watch (computer, NEWS). Turn it back on and you can take this one.', { vars: COUNTRY });
ov('ShopView.cs', 'Your {0} handbook is OUTDATED. Click the COMPUTER, then SHOP: the update is {1}. Then take the job.', 'Your {country} handbook is OUTDATED. Click the COMPUTER, then SHOP: the update is {money}. Then take the job.', { vars: { ...COUNTRY, ...MONEY } });
ov('ShopView.cs', 'Call {0} back to the stool for a new photo? It costs a little of {1} patience. ', 'Call {name} back to the stool for a new photo? It costs a little of {gender, select, male {his} other {her}} patience.', { vars: { ...NAME, ...GENDER }, note: SENT });
ov('ShopView.cs', 'Still printing. {0}%.', 'Still printing. {pct}%.', { vars: PCT });
ov('ShopView.cs', 'Door sign: OPEN / CLOSED', 'Door sign: OPEN / CLOSED', { note: 'Tooltip. OPEN / CLOSED must match the words on the door sign.' });

// ------------------------------------------------------------------ Tutorial coach
ov('TutorialCoach.cs', 'Photo, papers, print, bind, paid. Tomorrow they come faster. ', 'Photo, papers, print, bind, paid. Tomorrow they come faster.', { note: SENT });
ov('TutorialCoach.cs', '{0} has rules about photos. Read them first. HANDBOOK.', '{country.the|cap} has rules about photos. Read them first. HANDBOOK.', { vars: COUNTRY });
ov('TutorialCoach.cs', '{0} wants {1}. Pull it down.', '{country.the|cap} wants {color}. Pull it down.', { vars: { ...COUNTRY, ...COLOR }, note: 'The country wants that backdrop colour; pull the backdrop down.' });
ov('TutorialCoach.cs', 'No glasses for {0}. GLASSES OFF.', 'No glasses for {country.acc}. GLASSES OFF.', { vars: COUNTRY });
ov('TutorialCoach.cs', 'Straight face. {0} doesn\'t do smiles. Tell him.', 'Straight face. {country.the|cap} doesn\'t do smiles. Tell him.', { vars: COUNTRY });
ov('TutorialCoach.cs', 'RIGHT', 'RIGHT', { ctx: 'dir' });
ov('TutorialCoach.cs', 'LEFT', 'LEFT', { ctx: 'dir' });
ov('TutorialCoach.cs', 'UP', 'UP', { ctx: 'dir' });
ov('TutorialCoach.cs', 'DOWN', 'DOWN', { ctx: 'dir' });
ov('TutorialCoach.cs', 'He\'s off centre. Drag the background {0}: his face on the cross.', 'He\'s off centre. Drag the background {dir}: his face on the cross.', { vars: DIR_LR });
ov('TutorialCoach.cs', 'Closer to the middle. Drag the background {0}: his face on the cross.', 'Closer to the middle. Drag the background {dir}: his face on the cross.', { vars: DIR_LR });
ov('TutorialCoach.cs', '{0}, photo page: {1} backdrop. ', '{country}, photo page: {color} backdrop.', { vars: { ...COUNTRY, ...COLOR }, note: 'First sentence of a summary note. ' + SENT });
ov('TutorialCoach.cs', 'Glasses OK. ', 'Glasses OK.', { note: SENT });
ov('TutorialCoach.cs', 'No glasses. ', 'No glasses.', { note: SENT });
ov('TutorialCoach.cs', 'Hats OK. ', 'Hats OK.', { note: SENT });
ov('TutorialCoach.cs', 'No hats. ', 'No hats.', { note: SENT });
ov('TutorialCoach.cs', 'Smiles OK. ', 'Smiles OK.', { note: SENT });
ov('TutorialCoach.cs', 'No smiling. ', 'No smiling.', { note: SENT });
ov('TutorialCoach.cs', 'Head size {0}: top of hair to chin. Got it? Press H.', 'Head size {range}: top of hair to chin. Got it? Press H.', { vars: RANGE, note: SENT });
ov('TutorialCoach.cs', ' CROP it again.', 'CROP it again.', { note: 'Follows a sentence saying what is wrong. ' + SENT });
ov('TutorialCoach.cs', 'You\'ve cut off the top of his head. Drag the frame {0}: top of his hair on the dashed line.', 'You\'ve cut off the top of his head. Drag the frame {dir}: top of his hair on the dashed line.', { vars: DIR_UD });
ov('TutorialCoach.cs', 'Drag the frame {0}: top of his hair on the dashed line.', 'Drag the frame {dir}: top of his hair on the dashed line.', { vars: DIR_UD });
ov('TutorialCoach.cs', 'Slide the frame {0}: nose on the centre line.', 'Slide the frame {dir}: nose on the centre line.', { vars: DIR_LR });
ov('TutorialCoach.cs', 'Head\'s {0}, a touch too small. Drag a corner IN a little.', 'Head\'s {pct}, a touch too small. Drag a corner IN a little.', { vars: { pct: 'a percentage incl. the % sign' } });
ov('TutorialCoach.cs', 'Head\'s {0}, a touch too big. Drag a corner OUT a little.', 'Head\'s {pct}, a touch too big. Drag a corner OUT a little.', { vars: { pct: 'a percentage incl. the % sign' } });
ov('TutorialCoach.cs', 'Head\'s too small: {0}%, the rule says {1}.', 'Head\'s too small: {pct}%, the rule says {range}.', { vars: { ...PCT, ...RANGE } });
ov('TutorialCoach.cs', 'Too tight: head {0}%, the rule says {1}.', 'Too tight: head {pct}%, the rule says {range}.', { vars: { ...PCT, ...RANGE } });
ov('TutorialCoach.cs', 'He\'s off centre: slide the frame {0}, nose on the centre line.', 'He\'s off centre: slide the frame {dir}, nose on the centre line.', { vars: DIR_LR });
ov('TutorialCoach.cs', '{0}, left page: category, cover, pages, date format. Got it? Press H.', '{country}, left page: category, cover, pages, date format. Got it? Press H.', { vars: COUNTRY, note: 'Handbook passport page: the left page lists those rules.' });
ov('TutorialCoach.cs', 'Template: {0}.', 'Template: {country|upper}.', { vars: COUNTRY });
ov('TutorialCoach.cs', 'Dates go the template\'s way: {0}. Not his way.', 'Dates go the template\'s way: {pattern}. Not his way.', { vars: { pattern: 'a date pattern such as DD.MM.YYYY, already translated' } });
ov('TutorialCoach.cs', 'Issued today. Expires in {0} years. {1}. Today\'s date is up in the corner.', 'Issued today. Expires in {n, plural, one {# year} other {# years}}. {pattern}. Today\'s date is up in the corner.', { vars: { n: 'validity in years (5 or 10)', pattern: 'date pattern, already translated' } });
ov('TutorialCoach.cs', '{0} changed its rules. Your binder\'s out of date. Click the COMPUTER, then SHOP.', '{country.the|cap} changed its rules. Your binder\'s out of date. Click the COMPUTER, then SHOP.', { vars: COUNTRY });
ov('TutorialCoach.cs', 'SHOP. The {0} update is in there.', 'SHOP. The {country} update is in there.', { vars: COUNTRY });
ov('TutorialCoach.cs', '{0} changed the rules. UPDATE your binder: {1}.', '{country.the|cap} changed the rules. UPDATE your binder: {money}.', { vars: { ...COUNTRY, ...MONEY } });
ov('TutorialCoach.cs', 'Updated. ', 'Updated.', { note: SENT });
ov('TutorialCoach.cs', '{0}\'s section is here too ({1}): the German client needs it. ', 'The {country} section is here too ({money}): the German client needs it.', { vars: { ...COUNTRY, ...MONEY }, note: 'The German client is Anja (Day 2). ' + SENT });
ov('TutorialCoach.cs', 'And gear is half off today. ', 'And gear is half off today.', { note: SENT });
ov('TutorialCoach.cs', 'And gear is {0}% off today. ', 'And gear is {pct}% off today.', { vars: PCT, note: SENT });
ov('TutorialCoach.cs', '{0} wants {1}. No section, no job. Click the COMPUTER, then SHOP: it\'s {2}. Or tell {3} no.', '{name} wants {country}. No section, no job. Click the COMPUTER, then SHOP: it\'s {money}. Or tell {gender, select, male {him} other {her}} no.', { vars: { ...NAME, ...COUNTRY, ...MONEY, ...GENDER }, note: '"wants France" = wants a French passport.' });
ov('TutorialCoach.cs', '{0}: BUY. Then {1} gets a real answer.', '{country}: BUY. Then {name} gets a real answer.', { vars: { ...COUNTRY, ...NAME } });
ov('TutorialCoach.cs', 'Your {0} pages are OUT OF DATE and this is a {1} job. Click the COMPUTER, then SHOP: the update is {2}.', 'Your {country} pages are OUT OF DATE and this is a {country.adj} job. Click the COMPUTER, then SHOP: the update is {money}.', { vars: { ...COUNTRY, ...MONEY } });
ov('TutorialCoach.cs', '{0}: UPDATE. The NEWS says what changed.', '{country}: UPDATE. The NEWS says what changed.', { vars: COUNTRY });
ov('TutorialCoach.cs', 'SHOP. {0}\'s pages are in there.', 'SHOP. The {country} pages are in there.', { vars: COUNTRY });
ov('TutorialCoach.cs', '- R.', '- R.', { note: 'Signature on R.\'s notes. R. is the shop owner\'s initial: keep "R.".' });

// ------------------------------------------------------------------ Sim
drop('AchievementBook.cs', ' (banked)', 'debug'); drop('AchievementTracker.cs', 'Unlock ', 'debug');
for (const id of ['HAGGLER', 'FLAWLESS', 'CANDLELIGHT', 'INCOGNITO']) drop('AchievementCatalog.cs', id, 'achievement id');
ov('AchievementCatalog.cs', 'Legit Enough', 'Legit Enough', { note: 'Achievement name = the game\'s title. Use the same phrase as the localized tagline (e.g. Chinese 够真就行).' });
ov('News.cs', 'WORLD', 'WORLD', { ctx: 'news', note: 'Newspaper section name.' });
ov('News.cs', 'LOCAL', 'LOCAL', { ctx: 'news', note: 'Newspaper section name.' });
ov('News.cs', 'SHOP', 'SHOP', { ctx: 'news', note: 'Newspaper section about YOUR shop (power cuts, printer, sales). Not the computer\'s SHOP app.' });
for (const [h, b] of [
  ['RAIN EXPECTED ALL WEEK', 'Umbrella sales up. Mood down.'],
  ['LOCAL CAFE CLOSES AFTER 40 YEARS', 'Regulars say the coffee was never good, but they\'ll miss it.'],
  ['MAYOR PROMISES CLEANER STREETS', 'Again.'],
  ['STRAY CAT ELECTED \'MASCOT OF THE MONTH\'', 'The cat could not be reached for comment.'],
  ['TRAM LINE 4 DELAYED INDEFINITELY', 'Commuters advised to \'just walk\'.'],
  ['NEW PHONE MODEL SELLS OUT', 'Nobody can explain what\'s different about it.'],
  ['POLICE CHIEF: \'CRIME IS DOWN\'', 'Crime unavailable for comment.'],
  ['FOOTBALL CLUB LOSES AGAIN', 'Fans remain loyal, tired.'],
]) drop('News.cs', h + '|' + b, 'split into headline + body in extras');
ov('News.cs', 'INCREASED SCREENING FOR {0} TRAVEL', 'INCREASED SCREENING FOR {country|upper} TRAVEL', { vars: COUNTRY, note: 'Headline in capitals. Use any country form with |upper.' });
ov('News.cs', 'Border officials announce \'enhanced document checks\' for travellers to {0}.', 'Border officials announce \'enhanced document checks\' for travellers {country.to}.', { vars: COUNTRY });
ov('News.cs', '{0} BORDER STAFF ON STRIKE', '{country|upper} BORDER STAFF ON STRIKE', { vars: COUNTRY });
ov('News.cs', '{0} APPLICATION BACKLOG', '{country|upper} APPLICATION BACKLOG', { vars: COUNTRY, note: 'Official passport/visa applications are delayed.' });
ov('News.cs', 'Official appointments for {0} are booked for months. Some people won\'t wait.', 'Official appointments for {country.acc} are booked for months. Some people won\'t wait.', { vars: COUNTRY });
ov('News.cs', '{0} INTRODUCES NEW TRAVEL REGULATIONS', '{country|upper} INTRODUCES NEW TRAVEL REGULATIONS', { vars: COUNTRY });
ov('News.cs', '{0} TIGHTENS AIRPORT SECURITY', '{country|upper} TIGHTENS AIRPORT SECURITY', { vars: COUNTRY });
ov('News.cs', 'It still prints. Slowly. A repair costs {0} (SHOP tab).', 'It still prints. Slowly. A repair costs {money} (SHOP tab).', { vars: MONEY });
ov('News.cs', 'Photo background: {0} -> {1}', 'Photo background: {old} -> {new}', { vars: { old: 'colour label, already translated', new: 'colour label, already translated' }, note: 'Rule change line. Keep the arrow ->.' });
ov('News.cs', 'Cover colour: {0} -> {1}', 'Cover colour: {old} -> {new}', { vars: { old: 'colour label', new: 'colour label' } });
ov('News.cs', 'Document category: {0} -> {1}', 'Document category: {old} -> {new}', { vars: { old: 'TYPE A...', new: 'TYPE B...' } });
ov('News.cs', 'Pages: {0} -> {1}', 'Pages: {old} -> {new}', { vars: { old: 'number', new: 'number' } });
ov('News.cs', 'Head coverage: now {0} - {1}', 'Head coverage: now {min} - {max}', { vars: { min: 'percentage incl. % sign', max: 'percentage incl. % sign' } });
drop('SimEvent.cs', '{0} v{1} o{2} {3} {4}', 'debug');

drop('DemoCast.cs', '{due}', 'code token');
ov('DemoCast.cs', 'day two', 'day two', { note: 'Subject of R.\'s Day-2 e-mail. R.\'s notes quote it ("Mine says \\"day two\\""): use the same words there.' });
drop('DemoCast.cs', 'Word gets around. A Turkish client called. I put the Turkey section in your binder.\n\n', 'merged in extras');
drop('DemoCast.cs', 'A German client said she\'d come by before lunch. Germany\'s section is in the SHOP, right here on the computer ($250), if you want the job.\n\n', 'merged in extras');
drop('DemoCast.cs', 'And read the news. France changed its rules: the $80 update is in the SHOP too. Gear\'s half off today. — R.', 'merged in extras');
for (const s of ['KAYA', 'ELIF', 'BERLIN', 'MORI', 'KENJI', 'SAO PAULO', 'HALE', 'VIKTOR', 'ROTTERDAM', 'WEBER', 'ANJA', 'KYIV',
  'Kaya, Elif', 'Berlin', 'MORI Kenji', 'Sao Paulo', 'Hale, Viktor', 'Rotterdam', 'Anja Weber', 'Kyiv', 'Izmir', 'Osaka', 'Paris', 'Hamburg'])
  drop('DemoCast.cs', s, 'document data or city term (names and birthplaces stay in Latin letters)');
drop('DemoCast.cs', 'F', 'document code on the sheet');
drop('DemoCast.cs', '166 cm', 'height formatted by code'); drop('DemoCast.cs', '172 cm', 'height formatted by code');
drop('DemoCast.cs', '1.88 m', 'height formatted by code'); drop('DemoCast.cs', '171 cm', 'height formatted by code');
drop('DemoCast.cs', 'March 3, 1961', 'sheet date, rebuilt from sheet styles in extras');
drop('DemoCast.cs', '21 January 1981', 'sheet date, rebuilt from sheet styles in extras');
drop('DemoCast.cs', 'Male', 'sheet value term'); drop('DemoCast.cs', 'Female', 'sheet value term');
ov('DemoCast.cs', 'I can pay $380.', 'I can pay {money}.', { vars: MONEY, note: 'Elif\'s offer ($380).' });
ov('DemoCast.cs', 'I can pay $1,100.', 'I can pay {money}.', { vars: MONEY });
ov('DemoCast.cs', 'I can pay $520.', 'I can pay {money}.', { vars: MONEY });
ov('DemoCast.cs', '$1,200. Ready by ', '{money}. Ready by {time}, or I walk.', { vars: { ...MONEY, ...TIME }, note: 'Viktor, rush job: $1,200, ready by a deadline four hours from now.' });
drop('DemoCast.cs', ', or I walk.', 'merged into the line above');
drop('StoryCast.cs', 'HADDAD', 'document data'); drop('StoryCast.cs', 'SAMIR', 'document data'); drop('StoryCast.cs', 'YOUSSEF', 'document data');
drop('StoryCast.cs', 'TUNIS', 'document data'); drop('StoryCast.cs', 'Samir Haddad', 'document data'); drop('StoryCast.cs', 'HADDAD, Youssef', 'document data');
drop('StoryCast.cs', 'Tunis', 'document data'); drop('StoryCast.cs', 'Lyon', 'city term'); drop('StoryCast.cs', 'Male', 'sheet value term');
drop('StoryCast.cs', '174 cm', 'height formatted by code'); drop('StoryCast.cs', '1.81 m', 'height formatted by code');
drop('StoryCast.cs', '23 November 1970', 'sheet date, rebuilt from sheet styles in extras');
ov('StoryCast.cs', 'C:Remember me? You helped me.', 'Remember me? You helped me.', { note: 'Spoken by Samir, who came back with his brother. (The game strips its "C:" speaker marker.)' });
ov('StoryCast.cs', 'C:This is my brother, Youssef. He needs your help now.', 'This is my brother, Youssef. He needs your help now.', { note: 'Spoken by Samir.' });
ov('StoryCast.cs', 'I have $450. It\'s everything I have.', 'I have {money}. It\'s everything I have.', { vars: MONEY, note: 'Samir\'s offer ($450).' });
ov('StoryCast.cs', '$500. We saved it together.', '{money}. We saved it together.', { vars: MONEY, note: 'Youssef\'s offer ($500).' });

for (const s of ['FR', 'TR', 'DE', 'IT', 'UK', 'US', 'JP', 'KR', 'AE', 'IR']) drop('Countries.cs', s, 'country id');
for (const s of ['France', 'French', 'Turkey', 'Turkish', 'Germany', 'German', 'Italy', 'Italian', 'United Kingdom', 'British',
  'United States', 'American', 'Japan', 'Japanese', 'South Korea', 'Korean', 'United Arab Emirates', 'Emirati', 'Iran', 'Iranian'])
  drop('Countries.cs', s, 'country term');
for (const s of ['REPUBLIQUE FRANCAISE', 'TURKIYE CUMHURIYETI', 'BUNDESREPUBLIK DEUTSCHLAND', 'REPUBBLICA ITALIANA', 'UNITED KINGDOM',
  'UNITED STATES', 'JAPAN', 'REPUBLIC OF KOREA', 'UNITED ARAB EMIRATES', 'ISLAMIC REPUBLIC OF IRAN'])
  drop('Countries.cs', s, 'in-world document header: printed in the issuing country\'s own words, never translated');

ov('Handbook.cs', 'BASICS', 'BASICS', { note: 'Handbook tab: the general how-to pages.' });
ov('Handbook.cs', 'PHOTO', 'PHOTO', { ctx: 'tab', note: 'Handbook tab for a country\'s photo rules.' });
ov('Handbook.cs', 'PASSPORT', 'PASSPORT', { ctx: 'tab', note: 'Handbook tab for a country\'s passport rules.' });
ov('Handbook.cs', 'NOTES', 'NOTES', { ctx: 'tab', note: 'Handbook tab: R.\'s notes on a country.' });
ov('Handbook.cs', '{0} - PHOTO', '{country|upper} - PHOTO', { vars: COUNTRY });
ov('Handbook.cs', '{0} - PASSPORT', '{country|upper} - PASSPORT', { vars: COUNTRY });
ov('Handbook.cs', '{0} / PASSPORT', '{country|upper} / PASSPORT', { vars: COUNTRY, note: 'Name of the editor template to pick, as it appears in OFFICIAL-ISH 98.' });
ov('Handbook.cs', '{0} YEARS', '{n, plural, one {# YEAR} other {# YEARS}}', { vars: N });
ov('Handbook.cs', 'Issue date + {0} years', 'Issue date + {n, plural, one {# year} other {# years}}', { vars: N });
ov('Handbook.cs', '{0} - NOTES', '{country|upper} - NOTES', { vars: COUNTRY });

for (const m of ['JAN', 'FEB', 'MAR', 'APR', 'MAY', 'JUN', 'JUL', 'AUG', 'SEP', 'OCT', 'NOV', 'DEC']) drop('Labels.cs', m, 'document month code (DD MON YYYY): stays English, like real passports');
drop('Labels.cs', 'M', 'document code'); drop('Labels.cs', 'F', 'document code');
ov('Labels.cs', 'YYYY-MM-DD', 'YYYY-MM-DD', { note: 'Date pattern shown in the handbook. Keep the order and separators exactly; you may use your language\'s letters for day/month/year (e.g. German JJJJ-MM-TT).' });
ov('Labels.cs', 'DD MON YYYY', 'DD MON YYYY', { note: 'Date pattern. MON = the English 3-letter month (JAN, FEB...) as printed on passports; the month itself stays English.' });
ov('Labels.cs', 'PASSPORT', 'PASSPORT', { ctx: 'doc', note: 'Document type label (editor button, client sheet).' });
ov('Labels.cs', 'VISA', 'VISA', { ctx: 'doc', note: 'Document type label.' });
for (const s of ['WHITE', 'LIGHT GRAY', 'BLUE', 'RED']) ov('Labels.cs', s, s, { ctx: 'backdrop', note: 'Photo backdrop colour (camera swatch, handbook, R.\'s notes). Capitals.' });
for (const s of ['DARK RED', 'NAVY', 'BLACK', 'GREEN', 'BROWN']) ov('Labels.cs', s, s, { ctx: 'cover', note: 'Passport cover colour (editor button, handbook). Capitals.' });
ov('Labels.cs', 'DARK BROWN', 'DARK BROWN', { ctx: 'eye', note: 'Eye colour (editor choice, data page). Capitals.' });
for (const s of ['NEUTRAL', 'SMILING', 'GRINNING', 'ANGRY', 'NERVOUS', 'TIRED', 'SURPRISED']) ov('Labels.cs', s, s, { note: 'Facial expression in a photo. Capitals.' });

for (const s of ['the capital']) drop('NamePools.cs', s, 'city term');
drop('Time.cs', 'Day {0} {1}', 'debug');
drop('Time.cs', 'dddd, d MMMM yyyy', '.NET format string (replaced by the date-long template)');
ov('Time.cs', 'in {0} days', 'in {n, plural, one {# day} other {# days}}', { vars: { n: 'number of days (2 or more)' }, note: 'Capitalised standalone form (used like "Today"). The mid-sentence form is a separate string.' });
ov('Time.cs', '{0} days ago', '{n, plural, one {# day ago} other {# days ago}}', { vars: { n: 'number of days (2 or more)' }, note: 'Capitalised standalone form.' });
for (const m of ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'])
  drop('CustomerGenerator.cs', m, 'month term');
drop('CustomerGenerator.cs', 'F', 'document code'); drop('CustomerGenerator.cs', 'Male', 'sheet value term'); drop('CustomerGenerator.cs', 'Female', 'sheet value term');
ov('CustomerGenerator.cs', '{0} cm', '{n} cm', { vars: { n: 'height in centimetres' }, note: 'Client sheet: height as the customer wrote it.' });
for (const s of ['template {0} for {1}', '\'{0}\' vs \'{1}\'', '\'{0}\' should be {1}', '{0} vs {1}', '\'{0}\' vs {1}', 'should be {0}', 'MALE', 'FEMALE'])
  drop('DocumentEvaluator.cs', s, 'internal finding detail (not shown) or accepted input');
drop('Quality.cs', ' x{0}', 'debug'); drop('Quality.cs', 'PHOTO {0} | INFO {1} | FORMAT {2} | FINAL {3}', 'debug');
ov('GameSession.cs', 'Day {0}: {1}', 'Day {day}: {outcome}', { vars: { ...DAY, outcome: 'what became of the client, in capitals, already translated (MADE IT / CAUGHT...)' }, note: 'Client history log line.' });
ov('GameSession.cs', 'Handbook: {0}', 'Handbook: {country}', { vars: COUNTRY, note: 'Ledger line: bought that country\'s handbook section.' });
ov('GameSession.cs', 'Rent', 'Rent', { note: 'Ledger line.' });
ov('GameSession.cs', 'Electricity & water', 'Electricity & water', { note: 'Ledger line.' });
ov('GameSession.Visits.cs', '{0} gave me your number.', '{name} gave me your number.', { vars: { name: 'first name of a past client who sent this customer' } });
ov('GameSession.Visits.cs', 'Day {0}: left angry', 'Day {day}: left angry', { vars: DAY, note: 'Client history log line.' });
ov('GameSession.Visits.cs', '{0} is in the full game.', '{country} is in the full game.', { vars: COUNTRY });
ov('GameSession.Visits.cs', 'Day {0}: {1} passport, {2}', 'Day {day}: {item.bare}, {money}', { vars: { ...DAY, item: 'the document (term), e.g. {item.bare} = "French passport"', ...MONEY }, note: 'Client history log line.' });
ov('GameSession.Visits.cs', 'Day {0}: order #{1} cancelled ({2})', 'Day {day}: order #{order} cancelled ({reason})', { vars: { ...DAY, ...ORDER, reason: 'walked out / refused the document / gave up / shop gave up, already translated' } });
drop('GameSession.Visits.cs', 'C:', 'speaker marker');
drop('GameSession.Work.cs', 'XX', 'document number prefix');
ov('GameSession.Work.cs', 'Payment from {0}', 'Payment from {name}', { vars: NAME, note: 'Ledger line.' });
ov('GameSession.World.cs', 'Handbook update: {0}', 'Handbook update: {country}', { vars: COUNTRY, note: 'Ledger line.' });
ov('GameSession.World.cs', '{0} update', '{country} update', { vars: COUNTRY, note: 'What was bought (shown as "Bought: France update"): the handbook update for that country.' });
for (const s of ['UP', 'DOWN', 'LEFT', 'RIGHT', 'CENTER']) drop('HeadPose.cs', s, 'internal finding detail');
for (const s of ['photo shows someone else', '{0} instead of {1}', 'backdrop was still rolling', '{0}px', 'top of head cut', 'chin cut', 'head too low', 'head touches top'])
  drop('PhotoEvaluator.cs', s, 'internal finding detail (not shown)');

ov('Equipment.cs', "Snapmatic 2.1MP", "Snapmatic 2.1MP", { note: "Invented brand/model name: keep it as is (Latin letters)." });
ov('Equipment.cs', "Kestrel D40", "Kestrel D40", { note: "Invented brand/model name: keep it as is (Latin letters)." });
ov('Equipment.cs', "Halden Pro S", "Halden Pro S", { note: "Invented brand/model name: keep it as is (Latin letters)." });
ov('Equipment.cs', "Old Inkjet", "Old Inkjet", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Office LaserJet", "Office LaserJet", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Pressline 900", "Pressline 900", { note: "Invented brand/model name: keep it as is (Latin letters)." });
ov('Equipment.cs', "Beige Tower 98", "Beige Tower 98", { note: "Invented brand/model name: keep it as is (Latin letters)." });
ov('Equipment.cs', "Modern Desktop", "Modern Desktop", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Workstation XL", "Workstation XL", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Bedsheet Backdrops", "Bedsheet Backdrops", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Adjustable Backdrop Stand", "Adjustable Backdrop Stand", { note: "Descriptive equipment name: translate it." });
ov('Equipment.cs', "Studio Kit", "Studio Kit", { note: "Descriptive equipment name: translate it." });

// ------------------------------------------------------------------ Lines (restructured requests and offers)
ov('Lines.cs', 'I require a {0} {1}. Properly done.', 'I require {item.obj}. Properly done.', { vars: { item: 'the document (term): {item.obj} = "a French passport", {item.bare} = "French passport"' }, note: 'Wealthy customer\'s request.' });
ov('Lines.cs', '{0} {1}. Make it good.', '{item.bare|cap}. Make it good.', { vars: { item: 'the document (term)' }, note: 'Aggressive customer\'s request.' });
ov('Lines.cs', 'One {0} {1}, please. Hold the questions.', 'One {item.bare}, please. Hold the questions.', { vars: { item: 'the document (term)' }, note: 'Funny customer, ordering like at a snack bar ("hold the onions").' });
ov('Lines.cs', 'I need a {0} {1}.', 'I need {item.obj}.', { vars: { item: 'the document (term)' } });
ov('Lines.cs', 'I need to get to {0}. A {1} {2}.', 'I need to get {country.to}. {item.obj|cap}.', { vars: { ...COUNTRY, item: 'the document (term)' } });
ov('Lines.cs', 'My wife and kids are in {0}. I haven\'t seen them in two years.', 'My wife and kids are in {city}. I haven\'t seen them in two years.', { vars: CITY });
ov('Lines.cs', 'My mother is in {0}. She\'s sick. I have to get there.', 'My mother is in {city}. She\'s sick. I have to get there.', { vars: CITY });
ov('Lines.cs', 'There\'s a job waiting in {0}. Restaurant kitchen. Good money.', 'There\'s a job waiting in {city}. Restaurant kitchen. Good money.', { vars: CITY });
ov('Lines.cs', 'A cousin got me work in {0}. Construction.', 'A cousin got me work in {city}. Construction.', { vars: CITY });
ov('Lines.cs', 'There\'s someone in {0}. We met online. It\'s real, I swear.', 'There\'s someone in {city}. We met online. It\'s real, I swear.', { vars: CITY });
ov('Lines.cs', 'My fiance is in {0}. They won\'t give me a visa.', 'My fiance is in {city}. They won\'t give me a visa.', { vars: CITY });
ov('Lines.cs', 'I have meetings in {0}. My own passport is... complicated.', 'I have meetings in {city}. My own passport is... complicated.', { vars: CITY });
ov('Lines.cs', ' And I need it TODAY.', ' And I need it TODAY.', { note: 'Appended straight after an offer line when the job is urgent. KEEP a leading space if your language separates sentences with spaces; none for Chinese/Japanese.' });
const URG = { urgency: 'empty, or the separate sentence " And I need it TODAY." (it carries its own leading space)' };
ov('Lines.cs', 'I\'ll pay {0}. That should be generous.{1}', 'I\'ll pay {money}. That should be generous.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', 'I have {0}. It\'s everything I have.{1}', 'I have {money}. It\'s everything I have.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', '{0}. Take it.{1}', '{money}. Take it.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', 'I can offer {0} and my eternal gratitude.{1}', 'I can offer {money} and my eternal gratitude.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', 'I got... {0}. Somewhere. Yes.{1}', 'I got... {money}. Somewhere. Yes.{urgency}', { vars: { ...MONEY, ...URG }, note: 'Drunk customer.' });
ov('Lines.cs', 'I can pay {0}.{1}', 'I can pay {money}.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', 'Here\'s what I\'ve got: {0}.{1}', 'Here\'s what I\'ve got: {money}.{urgency}', { vars: { ...MONEY, ...URG } });
ov('Lines.cs', '{0}. Fine.', '{money}. Fine.', { vars: MONEY, note: 'Arrogant customer accepts the price.' });
ov('Lines.cs', '{0}. Deal.', '{money}. Deal.', { vars: MONEY });
ov('Lines.cs', '{0}. That\'s it. Don\'t push me.', '{money}. That\'s it. Don\'t push me.', { vars: MONEY });
ov('Lines.cs', 'Please... {0}. That\'s really all I can do.', 'Please... {money}. That\'s really all I can do.', { vars: MONEY });
ov('Lines.cs', 'Let\'s not be vulgar. {0}.', 'Let\'s not be vulgar. {money}.', { vars: MONEY });
ov('Lines.cs', '{0}. That\'s my final offer.', '{money}. That\'s my final offer.', { vars: MONEY });
ov('Lines.cs', 'I can do {0}. Final.', 'I can do {money}. Final.', { vars: MONEY });
ov('Lines.cs', 'I\'ll come back {0} at {1}.', 'I\'ll come back {when_lc} at {time}.', { vars: { ...WHEN_LC, ...TIME } });
ov('Lines.cs', 'Why does this say {0}?', 'Why does this say {country|upper}?', { vars: COUNTRY, note: 'The customer got a passport made on the wrong country\'s template.' });
ov('Lines.cs', '{0}. That\'s what it\'s worth.', '{money}. That\'s what it\'s worth.', { vars: MONEY, note: 'Customer pays less than agreed.' });
ov('Lines.cs', 'Deal. {0}.', 'Deal. {money}.', { vars: MONEY, note: 'Player reply option.' });
ov('Lines.cs', 'Make it {0}.', 'Make it {money}.', { vars: MONEY, note: 'Player reply option: counter-offer.' });
ov('Lines.cs', '{0}. Take it or leave it.', '{money}. Take it or leave it.', { vars: MONEY, note: 'Player reply option: big counter-offer.' });
ov('Lines.cs', 'I don\'t do {0}. Not yet.', 'I don\'t do {country}. Not yet.', { vars: COUNTRY, note: 'Player reply option: no handbook section for that country.' });
ov('Lines.cs', 'Not taking {0} jobs right now.', 'Not taking {country} jobs right now.', { vars: COUNTRY, note: 'Player reply option: the country is switched off in Border Watch.' });
ov('Lines.cs', 'Fine. {0}.', 'Fine. {money}.', { vars: MONEY, note: 'Player reply option.' });

// ------------------------------------------------------------------ Messages
for (const s of ['border', 'you', 'why']) ov('MessageTemplates.cs', s, s, { note: 'E-mail subject line from an angry past client, written in lowercase on purpose.' });
ov('MessageTemplates.cs', 'We are all together in {0}. I will never forget what you did.', 'We are all together in {city}. I will never forget what you did.', { vars: CITY });
ov('MessageTemplates.cs', 'I made it to {0}. She said yes!! Thank you!!', 'I made it to {city}. She said yes!! Thank you!!', { vars: CITY });
ov('MessageTemplates.cs', 'Meetings in {0} went well. Your work was adequate. I\'ll recommend you.', 'Meetings in {city} went well. Your work was adequate. I\'ll recommend you.', { vars: CITY });
ov('MessageTemplates.cs', 'Deported. Back where I started, minus {0}.', 'Deported. Back where I started, minus {money}.', { vars: MONEY });
ov('MessageTemplates.cs', 'She waited at arrivals in {0} for six hours. I was in a holding cell. Great job.', 'She waited at arrivals in {city} for six hours. I was in a holding cell. Great job.', { vars: CITY });
ov('MessageTemplates.cs', '{0} came to your shop a few weeks ago. Nobody has heard from {1} since. Do you know anything?', '{name} came to your shop a few weeks ago. Nobody has heard from {gender, select, male {him} other {her}} since. Do you know anything?', { vars: { ...NAME, ...GENDER } });
ov('MessageTemplates.cs', 'I\'m looking for {0}. Your number was in {1} coat pocket. Please call me.', 'I\'m looking for {name}. Your number was in {gender, select, male {his} other {her}} coat pocket. Please call me.', { vars: { ...NAME, ...GENDER } });
ov('MessageTemplates.cs', 'Friend of {0}', 'Friend of {name}', { vars: NAME, note: 'E-mail sender name.' });
ov('MessageTemplates.cs', 'R.', 'R.', { note: 'Sender: R., the shop owner. Keep "R.".' });
drop('MessageTemplates.cs', 'Keys are under the mat. The rent is due every night, the printer jams, the camera lags. ', 'merged in extras');
drop('MessageTemplates.cs', 'Everything you need is in the HANDBOOK. Read it. Then read it again.\n\n', 'merged in extras');
drop('MessageTemplates.cs', 'Photograph them, make the document, print it, bind it, hand it over, get paid. ', 'merged in extras');
drop('MessageTemplates.cs', 'Nobody needs it perfect. It needs to be legit enough.\n\nDon\'t get greedy. — R.', 'merged in extras');

// ------------------------------------------------------------------ v2 (2026-12-01): strings the first pass missed
// The skip heuristics took these for pixel rows, format codes or ids; translators found them.
ov('Lines.cs', 'Hmm.', 'Hmm.', { context: 'Customer speech bubble · Inspecting the finished passport (one of three variants)' });
ov('Lines.cs', 'Oops.', 'Oops.', { context: 'Customer speech bubble · the face slipped again during the photo (non-Funny customers)' });
ov('Lines.cs', 'Ow.', 'Ow.', { context: 'Customer speech bubble · the player dragged their head around in the camera view' });
ov('MessageTemplates.cs', 'please', 'please', { note: 'E-mail subject line from someone looking for a missing past client. Lowercase on purpose.' });
ov('DemoCast.cs', 'quiet', 'quiet', { note: 'Subject of R.\'s short afternoon e-mail on Day 2 ("Quiet afternoon. Close up early."). Lowercase on purpose.' });
ov('TutorialCoach.cs', 'GOOD.', 'GOOD.', { context: 'R.\'s sticky note · stamp that lands on the note when a tutorial step is done (one of GOOD. / RIGHT. / NICE. / OK.)' });
ov('TutorialCoach.cs', 'OK.', 'OK.', { context: 'R.\'s sticky note · stamp that lands on the note when a tutorial step is done (one of GOOD. / RIGHT. / NICE. / OK.)' });
ov('ReviewView.cs', 'rule', 'rule', { context: 'Photo summary on THE PHOTO screen · stands in for the country name in "Head 65% (rule 60-70%)" when no job is on file', note: 'Lowercase, inside brackets in a longer line.' });
ov('ReviewView.cs', 'centred', 'centred', { ctx: 'summary', context: 'Photo summary on THE PHOTO screen · "Head 65% (France 60-70%) · centred · top of head OK"', note: 'Lowercase item in a " · " list (the CENTRED checklist line is a separate string).' });
drop('RoomArt.cs', 'BASICS', 'tab colour key in RoomArt.TabColor, not painted text', { line: 1313 });

// ------------------------------------------------------------------ v2: save / load (added by the 1.0 release work)
const WHENSAVE = { when: 'a save point, already translated: "Day 12, after closing" or "Day 12, 14:30"' };
ov('DayViews.cs', 'Customers are still in the shop, so we can\'t save this moment. Next time you\'ll continue from {0}.', 'Customers are still in the shop, so we can\'t save this moment. Next time you\'ll continue from {when}.', { vars: WHENSAVE, context: 'Pause menu · confirm dialog when quitting while customers are inside' });
ov('DayViews.cs', 'Last save: ', 'Last save: {when}.', { vars: WHENSAVE, context: 'Pause menu · small line under the buttons' });
ov('DayViews.cs', ' Quitting now saves.', 'Quitting now saves.', { context: 'Pause menu · follows "Last save: ..." or "No save yet."', note: SENT });
ov('DayViews.cs', ' It saves when the shop is empty.', 'It saves when the shop is empty.', { context: 'Pause menu · follows "Last save: ..." or "No save yet."', note: SENT });
ov('TitleView.cs', 'Saved: {0} · {1}{2}', 'Saved: {when} · {money}{stamp}', { vars: { ...WHENSAVE, ...MONEY, stamp: 'empty, or " · " followed by the real date and time the file was saved (formatted by the game)' }, context: 'Title menu · line under CONTINUE describing the saved shop' });
ov('TitleView.cs', ' You can start a new business instead.', 'You can start a new business instead.', { context: 'Title menu · follows the reason a save could not be opened', note: SENT });
ov('TitleView.cs', 'Your saved shop ({0})', 'Your saved shop ({when}) will be overwritten when the new one opens. This can\'t be undone.', { vars: WHENSAVE, context: 'Title menu · confirm dialog for NEW BUSINESS when a save exists' });
ov('TitleView.cs', 'Your saved shop', 'Your saved shop will be overwritten when the new one opens. This can\'t be undone.', { context: 'Title menu · confirm dialog for NEW BUSINESS when a save exists but cannot be read' });
drop('TitleView.cs', ' will be overwritten when the new one opens. This can\'t be undone.', 'merged into the two full sentences');
drop('TitleView.cs', 'd MMM HH:mm', 'format string: the save stamp uses the date-time template');
ov('SaveSystem.cs', 'Your last save couldn\'t be opened. ', 'Your last save couldn\'t be opened. We opened the backup from {when} instead.', { vars: WHENSAVE, context: 'Toast after loading a backup save' });
ov('SaveSystem.cs', 'Your last save is missing. ', 'Your last save is missing. We opened the backup from {when} instead.', { vars: WHENSAVE, context: 'Toast after loading a backup save' });
drop('SaveSystem.cs', 'We opened the backup from ', 'merged into the two full sentences');
drop('SaveSystem.cs', ' instead.', 'merged into the two full sentences');
ov('SaveSystem.cs', 'It couldn\'t be read (', 'It couldn\'t be read ({error}).', { vars: { error: 'a technical error name, kept in English (e.g. IOException)' }, context: 'Reason shown after "We couldn\'t open your saved shop."' });
ov('SaveSystem.cs', 'We couldn\'t open your saved shop. ', 'We couldn\'t open your saved shop. {reason}', { vars: { reason: 'one sentence, already translated: why (The file is damaged. / It isn\'t a save from the full game. ...)' }, context: 'Title menu · confirm dialog "Can\'t open your shop"' });
ov('SaveCodec.cs', 'Day {0}, after closing', 'Day {day}, after closing', { vars: DAY, context: 'Name of a save point (title menu, pause menu)' });
ov('SaveCodec.cs', 'Day {0}, {1}', 'Day {day}, {time}', { vars: { ...DAY, ...TIME }, context: 'Name of a save point (title menu, pause menu)' });
ov('SaveCodec.cs', 'It was made by a newer version of the game (save format {0}, this one reads up to {1}). Update the game to continue it.', 'It was made by a newer version of the game (save format {version}, this one reads up to {max}). Update the game to continue it.', { vars: { version: 'a number', max: 'a number' }, context: 'Reason a save could not be opened (shown to the player)' });
for (const s of ['The save has no summary.', 'This is not a Legit Enough save.', 'Can\'t save now: ', 'The save has no format version.', 'The save is damaged ('])
  drop('SaveCodec.cs', s, 'developer diagnostic (players see "The file is damaged.")');
for (const s of ['The save is missing "{0}".', 'The save is empty.', 'Bad save data at character {0}: {1}.'])
  drop('SaveJson.cs', s, 'developer diagnostic (players see "The file is damaged.")');
for (const s of ['The save has no random generator state.', 'The save\'s random generator is from a different stream.', 'Different RNG streams.'])
  drop('SavePartials.cs', s, 'developer diagnostic');
for (const s of ['differs at ', ' vs ...']) drop('SaveCodec.cs', s, 'developer diagnostic');
// Save messages players see (everything else in the save code is skipped by the builder).
ov('SaveSystem.cs', 'Saving is off.', 'Saving is off.', { context: 'Why a save could not be made or opened (rare: saving disabled)' });
ov('SaveSystem.cs', 'The file is damaged.', 'The file is damaged.', { context: 'Reason shown after "We couldn\'t open your saved shop."' });
ov('SaveSystem.cs', 'There is no saved shop.', 'There is no saved shop.', { context: 'Title menu · confirm dialog "Can\'t open your shop"' });
ov('GameSession.Save.cs', 'The demo doesn\'t save.', 'The demo doesn\'t save.', { context: 'Why the game cannot save right now' });
ov('GameSession.Save.cs', 'Someone is sitting for a photo.', 'Someone is sitting for a photo.', { context: 'Why the game cannot save right now' });
ov('GameSession.Save.cs', 'Customers are still in the shop.', 'Customers are still in the shop.', { context: 'Why the game cannot save right now' });
ov('SaveCodec.cs', 'It isn\'t a save from the full game.', 'It isn\'t a save from the full game.', { context: 'Reason a save could not be opened (shown to the player)' });
for (const s of ['unexpected \'{0}\'', 'expected ', 'bad escape \\{0}']) drop('SaveJson.cs', s, 'developer diagnostic');

// v2: credits strings in the new title code (the license filter caught the first one)
ov('TitleView.cs', 'Made with Unity. Steam support uses Steamworks.NET by Riley Labrecque (MIT License).', 'Made with Unity. Steam support uses Steamworks.NET by Riley Labrecque (MIT License).', { context: 'Title menu · credits line', note: 'Keep Unity, Steamworks.NET, Riley Labrecque and MIT License in Latin letters.' });
ov('TitleView.cs', 'LICENSES', 'LICENSES', { ctx: 'credits', context: 'Title menu · credits · button that opens the third-party software licences' });

// v2: contexts the first pass got wrong (reported by the translators)
ov('DemoCast.cs', 'Quiet afternoon. Close up early.', 'Quiet afternoon. Close up early.', { context: "R.'s short e-mail on the Day 2 afternoon (subject \"quiet\"), in R.'s clipped voice" });
ov('MessageTemplates.cs', 'the shop', 'the shop', { note: "Subject line of R.'s welcome e-mail on Day 1. Lowercase on purpose." });
ov('News.cs', 'WHITE now. Not gray. They changed it.', 'WHITE now. Not gray. They changed it.', { context: "R.'s handwritten note added to the France photo page of the handbook after the rule change (Day 2)", note: 'WHITE and gray are backdrop colours: use your translations of WHITE and LIGHT GRAY.' });

module.exports = { OVERRIDES: O };

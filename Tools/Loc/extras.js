// Strings the code does not contain verbatim yet (sentences rebuilt from fragments, enum labels,
// date patterns, new UI for the language picker) and the terms that templates plug in.
'use strict';

const SENT = 'Joined to the neighbouring sentences by the game (with a space; no space in Chinese/Japanese).';
const MONEY = { money: 'an amount of money, already formatted (e.g. $450)' };
const COUNTRY = { country: 'a country (term; use any of its forms)' };

const EXTRAS = [
  // ---------------------------------------------------------------- full-game nudges (replace "X is" + " in the full game.")
  { group: 'pc', en: 'Visas are in the full game.', context: 'Toast when clicking something locked in the demo', where: 'Game/Computer/ComputerView.cs:420' },
  { group: 'pc', en: '{country} is in the full game.', vars: COUNTRY, context: 'Toast when clicking a country locked in the demo', where: 'Game/Computer/ComputerView.cs:599' },
  { group: 'pc', en: '{item} is in the full game.', vars: { item: 'an equipment name (e.g. Halden Pro S)' }, context: 'Toast when clicking equipment locked in the demo', where: 'Game/Computer/ComputerView.cs:1041' },
  { group: 'pc', en: 'These are in the full game.', context: 'Toast when clicking the locked countries in Border Watch', where: 'Game/Computer/ComputerView.cs:835' },
  { group: 'pc', en: 'Wishlist us on Steam!', context: 'Appended to the "... is in the full game." toasts when there is room', note: SENT, where: 'Game/Computer/ComputerView.cs:1134' },

  // ---------------------------------------------------------------- demo end
  { group: 'end', en: 'That\'s the demo: two days behind the counter. In the full game the shop stays open, the borders keep changing and word of your work keeps spreading.', context: 'Demo end screen, lead paragraph', where: 'Game/Day/DemoEndView.cs:33' },
  { group: 'end', en: '{name} made it:', vars: { name: 'client first name (Latin letters)' }, context: 'Demo end: "A FEW DAYS LATER..." a client\'s message follows in quotes', where: 'Game/Day/DemoEndView.cs:93' },
  { group: 'end', en: '{name} was caught:', vars: { name: 'client first name' }, context: 'Demo end: a client\'s angry message follows in quotes', where: 'Game/Day/DemoEndView.cs:94' },
  { group: 'end', en: 'About {name}:', vars: { name: 'client first name' }, context: 'Demo end: a message about a missing client follows in quotes', where: 'Game/Day/DemoEndView.cs:95' },
  { group: 'end', en: '{n, plural, one {{names} hasn\'t written yet. The story continues in the full game.} other {{names} haven\'t written yet. Their stories continue in the full game.}}', vars: { n: 'how many clients', names: 'their first names, joined by the game ("Elif and Anja")' }, context: 'Demo end screen', where: 'Game/Day/DemoEndView.cs:100' },
  { group: 'end', en: 'Waiting for you: {names}.', vars: { names: 'first names, joined by the game' }, context: 'Demo end screen: clients you will meet in the full game', where: 'Game/Day/DemoEndView.cs:137' },

  // ---------------------------------------------------------------- list joins
  { group: 'root', ctx: 'list', en: '{a}, {b}', vars: { a: 'the list so far', b: 'the next item' }, context: 'How the game joins list items (all but the last two)', note: 'Change only the separator. Chinese/Japanese usually use 、' },
  { group: 'root', ctx: 'list', en: '{a} and {b}', vars: { a: 'the list so far', b: 'the last item' }, context: 'How the game joins the last two items of a list ("Japan, South Korea and Iran")' },

  // ---------------------------------------------------------------- long messages that were split across literals
  { group: 'demo', en: 'Word gets around. A Turkish client called. I put the Turkey section in your binder.\n\nA German client said she\'d come by before lunch. Germany\'s section is in the SHOP, right here on the computer ({price}), if you want the job.\n\nAnd read the news. France changed its rules: the {update} update is in the SHOP too. Gear\'s half off today. — R.', vars: { price: 'price of the Germany section ($250)', update: 'price of the France update ($80)' }, context: 'R.\'s e-mail on the morning of Day 2 (subject "day two")', note: 'Keep the blank lines (\\n\\n). Signed "— R.".', where: 'Sim/Content/DemoCast.cs:42' },
  { group: 'mail', en: 'Keys are under the mat. The rent is due every night, the printer jams, the camera lags. Everything you need is in the HANDBOOK. Read it. Then read it again.\n\nPhotograph them, make the document, print it, bind it, hand it over, get paid. Nobody needs it perfect. It needs to be legit enough.\n\nDon\'t get greedy. — R.', context: 'R.\'s welcome e-mail on Day 1 (subject "the shop")', note: '"legit enough" is the game\'s title: use the same phrase as your tagline. Keep the blank lines.', where: 'Sim/Content/MessageTemplates.cs:107' },

  // ---------------------------------------------------------------- newspaper filler (was "HEADLINE|Body")
  ...[
    ['RAIN EXPECTED ALL WEEK', 'Umbrella sales up. Mood down.'],
    ['LOCAL CAFE CLOSES AFTER 40 YEARS', 'Regulars say the coffee was never good, but they\'ll miss it.'],
    ['MAYOR PROMISES CLEANER STREETS', 'Again.'],
    ['STRAY CAT ELECTED \'MASCOT OF THE MONTH\'', 'The cat could not be reached for comment.'],
    ['TRAM LINE 4 DELAYED INDEFINITELY', 'Commuters advised to \'just walk\'.'],
    ['NEW PHONE MODEL SELLS OUT', 'Nobody can explain what\'s different about it.'],
    ['POLICE CHIEF: \'CRIME IS DOWN\'', 'Crime unavailable for comment.'],
    ['FOOTBALL CLUB LOSES AGAIN', 'Fans remain loyal, tired.'],
  ].flatMap(([h, b], i) => [
    { group: 'news', en: h, context: 'Newspaper in the computer\'s NEWS app · local filler headline (caps)', where: `Sim/Business/News.cs:${46 + i}` },
    { group: 'news', en: b, context: `Newspaper · one-line article under the headline "${h}"`, where: `Sim/Business/News.cs:${46 + i}` },
  ]),

  // ---------------------------------------------------------------- the complaint fallback (was a hole expression)
  { group: 'line', en: 'Why does this say THAT?', context: 'Customer complaint: the passport was made on an unknown template', where: 'Sim/Content/Lines.cs:200' },

  // ---------------------------------------------------------------- ledger categories (the code used English keys)
  { group: 'day', ctx: 'ledger', en: 'Equipment', context: 'Day report expense line', where: 'Game/Day/DayViews.cs:147' },
  { group: 'day', ctx: 'ledger', en: 'Handbook', context: 'Day report expense line: handbook sections and updates', where: 'Game/Day/DayViews.cs:148' },

  // ---------------------------------------------------------------- enum labels that were shown via ToString()
  ...['SUCCESS', 'FAILED', 'UNKNOWN', 'MISSING', 'RETURNING'].map(s => ({ group: 'pc', ctx: 'status', en: s, context: 'Client status / outcome in capitals (computer CLIENTS app, client history)', note: { SUCCESS: 'the client got through the border', FAILED: 'the client was caught', UNKNOWN: 'no news yet', MISSING: 'the client vanished', RETURNING: 'a past client came back' }[s], where: 'Game/Computer/ComputerView.cs:701' })),
  ...['DELIVERED', 'CANCELLED', 'EXPIRED'].map(s => ({ group: 'pc', ctx: 'order', en: s, context: 'Order status chip in capitals (computer ORDERS app)', where: 'Game/Computer/ComputerView.cs:325' })),
  ...['LOW', 'MODERATE', 'HIGH'].map(s => ({ group: 'pc', ctx: 'risk', en: s, context: 'Border Watch table, RISK column (how likely clients get caught)', where: 'Game/Computer/ComputerView.cs:793' })),
  ...['CAMERA', 'PRINTER', 'COMPUTER', 'PHOTO STATION'].map(s => ({ group: 'pc', ctx: 'slot', en: s, context: 'Equipment slot heading in the SHOP app ("CAMERA: Snapmatic 2.1MP")', where: 'Game/Computer/ComputerView.cs:931' })),
  ...['BROWN', 'HAZEL', 'GREEN', 'BLUE', 'GRAY'].map(s => ({ group: 'label', ctx: 'eye', en: s, context: 'Eye colour (editor choice, passport data page). Capitals.', where: 'Sim/Content/Labels.cs:49' })),
  ...['beanie', 'cap', 'fedora'].map(s => ({ group: 'camera', en: s, context: 'Hat the customer took off, listed after "ON THE SIDE TABLE:". Lowercase.', where: 'Game/Photo/CameraView.cs:216' })),
  { group: 'sheet', en: 'Male', context: 'Client sheet: sex, as the customer wrote it', where: 'Sim/Customers/CustomerGenerator.cs:225' },
  { group: 'sheet', en: 'Female', context: 'Client sheet: sex, as the customer wrote it', where: 'Sim/Customers/CustomerGenerator.cs:225' },

  // ---------------------------------------------------------------- date patterns (shown in the handbook, R.'s notes)
  ...['DD.MM.YYYY', 'DD/MM/YYYY', 'MM/DD/YYYY', 'YYYY.MM.DD'].map(p => ({ group: 'label', en: p, context: 'Date pattern a country requires (handbook, R.\'s notes)', note: 'Keep the order and separators exactly. You may write day/month/year with your language\'s letters (German TT.MM.JJJJ, French JJ/MM/AAAA, Turkish GG.AA.YYYY); keep D/M/Y if that is what your players read.', where: 'Sim/Content/Labels.cs:79' })),

  // ---------------------------------------------------------------- client sheet: how customers write their birth date
  { group: 'sheet', ctx: 'date', en: '{d} {month} {yyyy}', vars: { d: 'day (3)', month: 'month name (term)', yyyy: 'year (1961)' }, context: 'Client sheet: birth date, handwriting style 1 of 4', note: 'Write the most natural long date of your language. The player must convert it into the passport\'s format, so it must stay unambiguous. Never drop the year or month.', where: 'Sim/Customers/CustomerGenerator.cs:216' },
  { group: 'sheet', ctx: 'date', en: '{month} {d}, {yyyy}', vars: { d: 'day', month: 'month name (term)', yyyy: 'year' }, context: 'Client sheet: birth date, handwriting style 2 of 4 (a different long style)', note: 'A second, different natural way to write a long date (another word order or punctuation). Must differ from style 1 if your language allows it.', where: 'Sim/Customers/CustomerGenerator.cs:217' },
  { group: 'sheet', ctx: 'date', en: '{yyyy}-{mm}-{dd}', vars: { yyyy: 'year', mm: 'month 01-12', dd: 'day 01-31' }, context: 'Client sheet: birth date, style 3 of 4 (numeric, year first)', note: 'Keep as is unless your players never see year-first numeric dates.', where: 'Sim/Customers/CustomerGenerator.cs:218' },
  { group: 'sheet', ctx: 'date', en: '{dd}/{mm}/{yyyy}', vars: { dd: 'day 13-31 (always > 12, so it cannot be mistaken for a month)', mm: 'month 01-12', yyyy: 'year' }, context: 'Client sheet: birth date, style 4 of 4 when the day is over 12 (numeric, day first)', note: 'Use your usual numeric separators (German 21.01.1981).', where: 'Sim/Customers/CustomerGenerator.cs:221' },
  { group: 'sheet', ctx: 'date', en: '{d} {mon}. {yyyy}', vars: { d: 'day 1-12', mon: 'abbreviated month (term form "abbr")', yyyy: 'year' }, context: 'Client sheet: birth date, style 4 of 4 when the day is 12 or less (abbreviated month)', where: 'Sim/Customers/CustomerGenerator.cs:222' },
  { group: 'sheet', en: '{m} m', vars: { m: 'height in metres with two decimals, formatted by the game with your decimal separator (1.88 or 1,88)' }, context: 'Client sheet: height in metres, as some customers write it', where: 'Sim/Customers/CustomerGenerator.cs:228' },

  // ---------------------------------------------------------------- calendar
  ...['today', 'tomorrow', 'yesterday'].map(s => ({ group: 'time', ctx: 'mid', en: s, context: 'Day word in the middle of a sentence ("I\'ll come back tomorrow at 10:00", "bound today 14:20")', where: 'Sim/Core/Time.cs:67' })),
  { group: 'time', ctx: 'mid', en: 'in {n, plural, one {# day} other {# days}}', vars: { n: 'days (2 or more)' }, context: 'Mid-sentence form ("I\'ll come back in 3 days at 10:00")', where: 'Sim/Core/Time.cs:70' },
  { group: 'time', ctx: 'mid', en: '{n, plural, one {# day ago} other {# days ago}}', vars: { n: 'days (2 or more)' }, context: 'Mid-sentence form ("bound 2 days ago 14:20")', where: 'Sim/Core/Time.cs:70' },
  { group: 'time', ctx: 'date-long', en: '{weekday}, {d} {month} {yyyy}', vars: { weekday: 'weekday name (term)', d: 'day number', month: 'month name (term)', m: 'month number', yyyy: 'year' }, context: 'Full date on the day report ("Monday, 6 October 2008")', note: 'Your language\'s usual long date. You may use {m} (month number) instead of {month}.', where: 'Sim/Core/Time.cs:58' },
  { group: 'time', ctx: 'date-short', en: '{d} {mon} {yyyy}', vars: { d: 'day', mon: 'abbreviated month (term form "abbr")', m: 'month number', yyyy: 'year' }, context: 'Short date in the computer\'s top bar, shown in capitals ("6 OCT 2008")', where: 'Sim/Core/Time.cs:61' },

  // ---------------------------------------------------------------- new: language picker, tagline, font credit
  { group: 'settings', en: 'LANGUAGE', context: 'Settings row label: choose the game language', note: 'Language names themselves are always shown in their own language (English, Türkçe, 한국어, 日本語, 简体中文, Español, Français, Deutsch); do not translate them.', where: 'Game/Day/SettingsView.cs (new)' },
  { group: 'title', en: 'LEGIT ENOUGH', ctx: 'tagline', context: 'Tagline under the logo, shown only in other languages (the logo stays in English)', note: 'Translate the title\'s meaning as a short, dry tagline: good enough to pass as real. Chinese used 够真就行。in the trailer.', where: 'Game/Day/TitleView.cs (new)' },
  { group: 'title', en: 'Chinese, Japanese and Korean text: Fusion Pixel Font by TakWolf (SIL Open Font License 1.1).', context: 'Credits line', note: 'Keep the font name, author and licence name in Latin letters.', where: 'Game/Day/TitleView.cs (new)' },
];

// ---------------------------------------------------------------- terms
const COUNTRY_FORMS = {
  name: 'bare name, as a label or subject ("France")',
  the: 'in running text, with an article if your language needs one ("the United States", "la France")',
  acc: 'as a direct object or after a preposition that needs it (German "die Türkei", Turkish "Fransa\'yı")',
  of: '"of France": genitive / possessive phrase',
  in: '"in France": location phrase with preposition or case',
  to: '"to France": direction phrase with preposition or case',
  adj: 'nationality adjective as used in "French jobs", "French clients" (pick the form that fits those uses)',
  short: 'very short label for a tiny order ticket, in capitals (FRANCE, GER, USA): at most 23 px in the 3×5 pixel font, about 5 letters, or 2 CJK characters',
};
const C = (id, name, adj, short, article) => {
  const the = article ? 'the ' + name : name;
  return { id: 'country.' + id, kind: 'country', forms: { name, the, acc: the, of: 'of ' + the, in: 'in ' + the, to: 'to ' + the, adj, short } };
};
const COUNTRIES = [
  C('FR', 'France', 'French', 'FRANCE'), C('TR', 'Turkey', 'Turkish', 'TURKEY'), C('DE', 'Germany', 'German', 'GER'),
  C('IT', 'Italy', 'Italian', 'ITALY'), C('UK', 'United Kingdom', 'British', 'UK', true), C('US', 'United States', 'American', 'USA', true),
  C('JP', 'Japan', 'Japanese', 'JAPAN'), C('KR', 'South Korea', 'Korean', 'KOREA'), C('AE', 'United Arab Emirates', 'Emirati', 'UAE', true),
  C('IR', 'Iran', 'Iranian', 'IRAN'),
];
const ITEM_FORMS = {
  bare: 'the document as a noun phrase without article ("French passport")',
  obj: 'the document as the object of "I need ..." with an indefinite article if your language uses one ("a French passport", German "einen französischen Pass")',
};
const ITEMS = COUNTRIES.flatMap(c => ['passport', 'visa'].map(doc => {
  const adj = c.forms.adj;
  const art = /^[AEIOU]/.test(adj) ? 'an ' : 'a ';
  return { id: `item.${c.id.split('.')[1]}.${doc}`, kind: 'item', forms: { bare: `${adj} ${doc}`, obj: `${art}${adj} ${doc}` } };
}));
const CITY_FORMS = { name: 'the city name in your language', in: '"in Lyon"', to: '"to Lyon"' };
const CITY_LIST = ['Lyon', 'Marseille', 'Paris', 'Lille', 'Toulouse', 'Istanbul', 'Izmir', 'Ankara', 'Antalya', 'Berlin', 'Hamburg', 'Munich',
  'Cologne', 'Milan', 'Naples', 'Rome', 'Turin', 'London', 'Manchester', 'Leeds', 'Chicago', 'New York', 'Houston', 'Osaka', 'Tokyo',
  'Nagoya', 'Seoul', 'Busan', 'Dubai', 'Abu Dhabi', 'Tehran', 'Isfahan', 'Tabriz', 'the capital'];
const CITIES = CITY_LIST.map(n => ({ id: 'city.' + n.replace(/^the /, '').replace(/\s+/g, ''), kind: 'city', forms: { name: n, in: 'in ' + n, to: 'to ' + n } }));
const MONTH_FORMS = { name: 'full month name ("March")', abbr: 'abbreviated month as handwritten ("Mar")', cal: 'month on the tiny wall calendar, in capitals, at most 3 letters (MAR) or one CJK word like 3月' };
const MONTH_NAMES = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const MONTHS = MONTH_NAMES.map((m, i) => ({ id: 'month.' + (i + 1), kind: 'month', forms: { name: m, abbr: m.slice(0, 3), cal: m.slice(0, 3).toUpperCase() } }));
const WEEKDAY_FORMS = { name: 'full weekday name ("Monday")', cal: 'weekday on the tiny wall calendar, in capitals, at most 3 letters (MON) or one CJK character' };
const WEEKDAYS = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']
  .map((d, i) => ({ id: 'weekday.' + (i + 1), kind: 'weekday', forms: { name: d, cal: d.slice(0, 3).toUpperCase() } }));

const FORMS = { country: COUNTRY_FORMS, item: ITEM_FORMS, city: CITY_FORMS, month: MONTH_FORMS, weekday: WEEKDAY_FORMS };
const TERMS = [...COUNTRIES, ...ITEMS, ...CITIES, ...MONTHS, ...WEEKDAYS].map(t => ({
  ...t,
  en: Object.values(t.forms).join(' | '),
  formsHelp: FORMS[t.kind],
}));

module.exports = { EXTRAS, TERMS };

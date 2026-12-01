// Proposed additions to Tools/ArtGen/fonts.js for the 8-language build (design preview).
// Same conventions as fonts.js: '#' = pixel, rows top to bottom separated by '|'.
// LegitPixel: row 0 = cap top, row 6 = baseline row, rows 7-8 = descenders, x-height starts row 2.
// LegitStamp: 8 rows, 2 px strokes; marks sit two rows above the cap with a one-row gap.
'use strict';

const BODY_ADD = {
  // French ligatures
  'Æ': '.#####|#.#...|#.#...|######|#.#...|#.#...|#.####',
  'Œ': '.#####|#.#...|#.#...|#.###.|#.#...|#.#...|.#####',
  'æ': '.......|.......|.##.##.|...#..#|.######|#..#...|.##.###',
  'œ': '.......|.......|.##.##.|#..#..#|#..####|#..#...|.##.###',
  // Quotes: French guillemets, German low quotes
  '«': '.....|.....|..#.#|.#.#.|#.#..|.#.#.|..#.#',
  '»': '.....|.....|#.#..|.#.#.|..#.#|.#.#.|#.#..',
  '‹': '...|...|..#|.#.|#..|.#.|..#',
  '›': '...|...|#..|.#.|..#|.#.|#..',
  '„': '.....|.....|.....|.....|.....|##.##|.#..#|#..#.',
  '‚': '..|..|..|..|..|##|.#|#.',
  // Spanish inverted marks
  '¿': '..#..|.....|..#..|.#...|#....|#...#|.###.',
  '¡': '#|.|#|#|#|#|#',
  // Narrow no-break space (French spacing before ; : ! ? and inside « »)
  ' ': '..|..|..|..|..|..|..',
};

const STAMP_MARKS_ADD = {
  '́': '...##.|..##..', // acute
  '̀': '.##...|..##..', // grave
  '̂': '.####.|##..##', // circumflex
  '̃': '.###.#|#.###.', // tilde
};

const STAMP_ADD = {
  'ß': '#####.|##..##|##.##.|##.##.|##..##|##..##|##..##|##.##.',
  'Æ': '.######|##.##..|##.##..|#######|##.##..|##.##..|##.##..|##.####',
  'Œ': '.######|##.##..|##.##..|##.####|##.##..|##.##..|##.##..|.######',
  '«': '.......|..##.##|.##.##.|##.##..|.##.##.|..##.##|.......|.......',
  '»': '.......|##.##..|.##.##.|..##.##|.##.##.|##.##..|.......|.......',
  '‹': '....|..##|.##.|##..|.##.|..##|....|....',
  '›': '....|##..|.##.|..##|.##.|##..|....|....',
  '„': '.....|.....|.....|.....|.....|.....|##.##|##.##|.#..#',
  '‚': '..|..|..|..|..|..|##|##|.#',
  '“': '.#..#|##.##|##.##|.....|.....|.....|.....|.....',
  '”': '##.##|##.##|.#..#|.....|.....|.....|.....|.....',
  '‘': '.#|##|##|..|..|..|..|..',
  '’': '##|##|.#|..|..|..|..|..',
  '¿': '..##..|..##..|......|..##..|.##...|##....|##..##|.####.',
  '¡': '##|##|..|##|##|##|##|##',
  '°': '.##.|#..#|#..#|.##.|....|....|....|....', // French "N°"
  ' ': '..|..|..|..|..|..|..|..',
};

// The 3x5 prop font (C# PixelFont.Tiny) has no accents today: it strips them. Proposed marks,
// drawn in the rows above the cap (y = -2 with a gap at -1; two-row marks start at -3) and a
// cedilla under the baseline. Props that show accented capitals need 2-3 px of headroom.
const TINY_MARKS = {
  '̇': { rows: '.#.', top: -2 },        // dot: İ
  '̈': { rows: '#.#', top: -2 },        // diaeresis: Ä Ö Ü
  '́': { rows: '.##', top: -2 },        // acute: Á É Í Ó Ú
  '̀': { rows: '##.', top: -2 },        // grave: À È Ù
  '̂': { rows: '.#.|#.#', top: -3 },    // circumflex: Â Ê Î Ô Û
  '̆': { rows: '#.#|.#.', top: -3 },    // breve: Ğ
  '̃': { rows: '.##|##.', top: -3 },    // tilde: Ñ
  '̧': { rows: '.#.|#..', top: 5 },     // cedilla: Ç Ş
};

module.exports = { BODY_ADD, STAMP_ADD, STAMP_MARKS_ADD, TINY_MARKS };

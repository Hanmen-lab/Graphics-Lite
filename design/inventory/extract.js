// Inventory of Graphics' UI: every control its inspectors draw, with where it sits and what it edits.
//
//   node design/inventory/extract.js <path to Graphics-full> [branch=Snow-2] [rainy branch=rainy-rework]
//
// Reads the inspector sources straight from git (no checkout needed) and writes graphics-ui.json next
// to this script. It is a static reading of IMGUI code, so it sees every branch of every `if` - the
// conditions are recorded with each control rather than evaluated. It is an approximation built for
// one job: making sure the playground and the port miss nothing. Read the source when in doubt.

'use strict';
const { execFileSync } = require('child_process');
const fs = require('fs');
const path = require('path');

const repo = process.argv[2] || 'D:/Graphics-full';
const branch = process.argv[3] || 'Snow-2';
const rainyBranch = process.argv[4] || 'rainy-rework';

const git = (...args) => execFileSync('git', ['-C', repo, ...args], { encoding: 'utf8', maxBuffer: 64 << 20 });
const show = (b, file) => git('show', b + ':' + file).replace(/\r\n/g, '\n');

// Which window tab each inspector file feeds.
const TABS = {
  'LightingInspector.cs': 'Environment',
  'GlobalSnowInspector.cs': 'Environment',
  'ReflectionProbeInspector.cs': 'Probes',
  'LightInspector.cs': 'Lights',
  'GIInspector.cs': 'Global Illumination',
  'PostProcessingInspector.cs': 'Post Processing',
  'VolumetricLights2Inspector.cs': 'Post Processing',
  'VolumetricLight2Inspector.cs': 'Lights',
  'VolumetricLights2Window.cs': 'Post Processing',
  'AntiAliasingInspector.cs': 'Anti-Aliasing',
  'SSSInspector.cs': 'SSS',
  'PresetInspector.cs': 'Presets',
  'SettingsInspector.cs': 'Settings',
  'ScreenshotInspector.cs': 'Screenshot',
};

// The drawing helpers (GUIUtility, UIKit and the fluent card builder), by what they draw.
const KINDS = {
  Slider: 'slider', SliderInt: 'slider', SliderOverride: 'slider', SliderAlpha: 'slider', SliderTemp: 'slider',
  SliderColorTemp: 'slider', SliderColorTint: 'slider', SliderColorVib: 'slider', SliderColorHue: 'slider',
  LightIntensity: 'slider',
  SliderColor: 'color', SliderColorVertical: 'color',
  Selection: 'choice', Selection2: 'choice', SelectionVertical: 'choice', MultiSelection: 'flags',
  SelectionNormals: 'choice', SelectionApply: 'choice', SelectionSSR: 'choice', SelectionAO: 'choice',
  SelectionTexture: 'texture', SelectionMask: 'layers', SelectionMaskVertical: 'layers', LightSelector: 'list',
  Toggle: 'toggle', ToggleAlt: 'toggle', ToggleWithText: 'toggle', ToggleNote: 'toggle', ToggleButton: 'toggle',
  Switch: 'switch', EffectSwitch: 'switch',
  Button: 'button', ButtonArranged: 'button',
  Text: 'text', TextSearch: 'text', TextSave: 'text',
  Dimension: 'vector',
  Label: 'label', Warning: 'note', Note: 'note', NoteText: 'note',
};
const CARD_OPEN = new Set(['BeginCard', 'BeginCardKeyed', 'Card']);

// ---- a small C# reader --------------------------------------------------------------------------

/** Strips comments and replaces string contents with placeholders, keeping offsets stable. */
function mask(src) {
  const strings = [];
  let out = '';
  for (let i = 0; i < src.length;) {
    const c = src[i], n = src[i + 1];
    if (c === '/' && n === '/') { while (i < src.length && src[i] !== '\n') { out += ' '; i++; } continue; }
    if (c === '/' && n === '*') { while (i < src.length && !(src[i] === '*' && src[i + 1] === '/')) { out += src[i] === '\n' ? '\n' : ' '; i++; } out += '  '; i += 2; continue; }
    if (c === '"' || ((c === '@' || c === '$') && n === '"') || (c === '$' && n === '@') || (c === '@' && n === '$')) {
      const verbatim = src.slice(i, i + 3).includes('@');
      while (src[i] !== '"') { out += ' '; i++; }
      i++;
      let s = '';
      while (i < src.length) {
        if (verbatim && src[i] === '"' && src[i + 1] === '"') { s += '"'; i += 2; continue; }
        if (!verbatim && src[i] === '\\') { s += src[i + 1]; i += 2; continue; }
        if (src[i] === '"') { i++; break; }
        s += src[i++];
      }
      strings.push(s);
      out += '"' + (strings.length - 1) + '"';
      continue;
    }
    if (c === '\'') { let j = i + 1; while (j < src.length && src[j] !== '\'') j += src[j] === '\\' ? 2 : 1; out += ' '.repeat(j - i + 1); i = j + 1; continue; }
    out += c; i++;
  }
  return { text: out, strings };
}

/** Splits a call's argument list at top-level commas. */
function args(text, open) {
  let depth = 0, start = open + 1;
  const out = [];
  for (let i = open; i < text.length; i++) {
    const c = text[i];
    if (c === '(' || c === '[' || c === '{') depth++;
    else if (c === ')' || c === ']' || c === '}') {
      depth--;
      if (depth === 0) { const a = text.slice(start, i).trim(); if (a) out.push(a); return { list: out, end: i }; }
    } else if (c === ',' && depth === 1) { out.push(text.slice(start, i).trim()); start = i + 1; }
  }
  return { list: out, end: text.length };
}

function literal(arg, strings) {
  if (arg === undefined) return undefined;
  const s = /^"(\d+)"$/.exec(arg);
  if (s) return strings[+s[1]];
  const num = /^-?\d+(\.\d+)?f?$/.exec(arg);
  if (num) return parseFloat(arg);
  return undefined;
}

function unmask(arg, strings) {
  return arg ? arg.replace(/"(\d+)"/g, (_, k) => JSON.stringify(strings[+k])).replace(/\s+/g, ' ') : arg;
}

// ---- walk one file ------------------------------------------------------------------------------

function inventory(file, src) {
  const { text, strings } = mask(src);
  const items = [];
  const blocks = [];          // { header, kind, caseLabel }
  let card = [];              // open UIKit cards
  let method = null, methodDepth = -1;
  let caseLabel = null, caseDepth = -1;
  let heading = null;         // the last Label("HEADER", "", true)
  let section = null;         // the last Switch(...) title
  let stmtStart = 0;

  const flush = (end) => {
    const stmt = text.slice(stmtStart, end);
    stmtStart = end + 1;
    const re = /(?:\b(UIKit)\s*\.\s*|\.\s*|\b)([A-Z][A-Za-z0-9]*)\s*(?:<[^<>()]*>)?\s*\(/g;
    let m;
    while ((m = re.exec(stmt))) {
      const name = m[2];
      const open = m.index + m[0].length - 1;
      const a = args(stmt, open);
      const label = literal(a.list[0], strings);
      if (CARD_OPEN.has(name)) { if (typeof label === 'string') card.push(label); continue; }
      if (name === 'EndCard') { card.pop(); continue; }
      const kind = KINDS[name];
      if (!kind) continue;
      if (kind === 'label' && typeof label === 'string' && (a.list.length < 2 || literal(a.list[1], strings) === '') && label === label.toUpperCase()) {
        heading = label;
        continue;
      }
      if (kind === 'switch' && typeof label === 'string') { section = label; heading = null; }
      const item = {
        tab: TABS[file],
        file,
        method,
        subtab: caseLabel,
        card: card[card.length - 1] || null,
        section,
        heading,
        kind,
        call: name,
        label: typeof label === 'string' ? label : unmask(a.list[0], strings),
        conditions: blocks.filter(b => b.kind === 'if' || b.kind === 'else').map(b => b.header),
      };
      if (kind === 'slider') {
        const nums = a.list.slice(1).map(x => literal(x, strings));
        const i = nums.findIndex(v => typeof v === 'number');
        if (i >= 0) { item.min = nums[i]; item.max = nums[i + 1]; }
        const fmt = a.list.map(x => literal(x, strings)).find((v, k) => k > 0 && typeof v === 'string');
        if (fmt) item.format = fmt;
      }
      if (kind === 'note' || kind === 'label') item.text = a.list.map(x => literal(x, strings)).filter(v => typeof v === 'string').join(' ');
      const bound = (a.list[1] || '').replace(/\.value$/, '');
      if (/^[\w.]+$/.test(bound)) item.binds = bound;
      items.push(item);
    }
  };

  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    if (c === ';') { flush(i); continue; }
    if (c === '{') {
      const header = text.slice(stmtStart, i).replace(/\s+/g, ' ').trim();
      flush(i);
      let kind = 'block';
      if (/^(else\s+)?if\b/.test(header)) kind = 'if';
      else if (/^else\b/.test(header)) kind = 'else';
      else if (/^switch\b/.test(header)) kind = 'switch';
      else if (/\b(static|private|internal|public|protected)\b[^=]*\b\w+\s*\(/.test(header) && !/=>/.test(header) && method === null) {
        const mm = /\b(\w+)\s*\([^()]*\)?\s*$/.exec(header.split('(')[0] + '(');
        method = /\b(\w+)\s*\($/.exec(header.split('(')[0] + '(')[1];
        methodDepth = blocks.length;
        card = []; heading = null; section = null; caseLabel = null;
        kind = 'method';
      }
      blocks.push({ header: unmask(header, strings), kind });
      continue;
    }
    if (c === '}') {
      flush(i);
      const b = blocks.pop();
      if (b && b.kind === 'method' && blocks.length === methodDepth) { method = null; methodDepth = -1; }
      if (blocks.length < caseDepth) { caseLabel = null; caseDepth = -1; }
      continue;
    }
    if (c === ':' ) {
      const head = text.slice(stmtStart, i);
      const cm = /\bcase\s+([\w.]+)\s*$/.exec(head) || /\bdefault\s*$/.exec(head);
      if (cm) { caseLabel = cm[1] ? cm[1].split('.').pop() : 'default'; caseDepth = blocks.length; stmtStart = i + 1; }
    }
  }
  return items;
}

// ---- run ------------------------------------------------------------------------------------

const files = git('ls-tree', '-r', '--name-only', branch, 'Shared/Inspector').split('\n')
  .filter(f => TABS[path.basename(f)]);

let all = [];
for (const f of files) {
  all = all.concat(inventory(path.basename(f), show(branch, f)));
}

// Rainy was reworked on its own branch; its section there replaces the older one.
try {
  const rainy = inventory('PostProcessingInspector.cs', show(rainyBranch, 'Shared/Inspector/PostProcessingInspector.cs'))
    .filter(i => /rain/i.test(i.method || '') || /rain/i.test(i.subtab || ''));
  if (rainy.length) {
    all = all.filter(i => !(i.file === 'PostProcessingInspector.cs' && (/rain/i.test(i.method || '') || /rain/i.test(i.subtab || ''))));
    rainy.forEach(i => { i.source = rainyBranch; });
    all = all.concat(rainy);
  }
} catch (e) {
  console.warn('No ' + rainyBranch + ' branch: Rainy comes from ' + branch + '.');
}

const out = path.join(__dirname, 'graphics-ui.json');
fs.writeFileSync(out, JSON.stringify({ source: { repo: path.basename(repo), branch, rainyBranch, commit: git('rev-parse', '--short', branch).trim() }, items: all }, null, 1));

const byTab = {};
for (const i of all) byTab[i.tab] = (byTab[i.tab] || 0) + 1;
console.log(all.length + ' controls -> ' + out);
console.log(Object.entries(byTab).map(([k, v]) => '  ' + k + ': ' + v).join('\n'));

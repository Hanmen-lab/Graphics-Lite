// The plugin's window, drawn the way UI/MainWindow.cs draws it: the same metrics, palette and
// widgets, generated from MODULES the same way the C# window is generated from its modules.
'use strict';

const RAIL_W = 128, PAGE_W = 300, HEAD_H = 22, LABEL_W = 84;
const VERSION = '0.3.0';
const $ = id => document.getElementById(id);
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const camel = k => k.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/([A-Z])([A-Z][a-z])/g, '$1 $2');
const labelOf = p => p.l || camel(p.k);
const BYID = Object.fromEntries(MODULES.map(m => [m.id, m]));
const store = {
  get(k, d) { try { const v = localStorage.getItem('hs2pp.' + k); return v == null ? d : JSON.parse(v); } catch (e) { return d; } },
  set(k, v) { try { localStorage.setItem('hs2pp.' + k, JSON.stringify(v)); } catch (e) { /* private window */ } },
};

// ------------------------------------------------------------------ values
const S = {
  vals: {},          // module id -> { key: value }        (global modules)
  objVals: {},       // object id -> module id -> { key: value }
  objects: JSON.parse(JSON.stringify(OBJECTS)),
  tab: 'Post Processing', sub: { 'Environment': 'Sky', 'Lights': 'Directional', 'Reflections': 'Probes', 'Post Processing': 'Color' },
  selected: { light: 'L1', probe: 'P1' },
  fold: {},          // module id -> true (folded) / false (open); unset follows the switch
  adv: {},           // module id -> "More settings" open
  bypass: false, visible: true, search: null, look: store.get('look', 'clean'),
  winX: 24, winY: 24,
  defaultPreset: '',
};
const listeners = [];
const onChange = f => listeners.push(f);
function changed(structural) { for (const f of listeners) f(structural); }

function defaultsOf(m) {
  const o = {};
  if (m.sw != null) o.Enabled = m.sw;
  for (const p of m.params) if (p.k) o[p.k] = Array.isArray(p.d) ? p.d.slice() : p.d;
  return o;
}
function resetAll() {
  for (const m of MODULES) {
    if (m.obj) for (const ob of S.objects[m.obj]) { (S.objVals[ob.id] = S.objVals[ob.id] || {})[m.id] = defaultsOf(m); }
    else S.vals[m.id] = defaultsOf(m);
  }
  // A scene's lights are not all alike: give the sample ones their own colours and directions.
  const L = (id, mod, o) => Object.assign(S.objVals[id][mod], o);
  L('L1', 'Light', { Sun: true, Intensity: 1.1 });
  L('L2', 'Light', { Color: '#ffffff', Intensity: 0.4, VerticalRotation: 10, HorizontalRotation: 0 });
  L('L3', 'Light', { Color: '#ffb766', Intensity: 2.5, Range: 6 });
  L('L4', 'Light', { Color: '#cfe0ff', Intensity: 3, Range: 14, SpotAngle: 38, VerticalRotation: 39, HorizontalRotation: 63 });
  L('L3', 'LightShadows', { Type: 2 }); L('L2', 'LightShadows', { Type: 0 });
}
resetAll();

function bucket(m, obj) { return m.obj ? S.objVals[obj][m.id] : S.vals[m.id]; }
function get(m, k, obj) { return bucket(m, obj)[k]; }
function set(m, k, v, obj, structural) {
  bucket(m, obj)[k] = v;
  if (k === 'Enabled') delete S.fold[m.id];
  changed(structural !== false);
}
function paramOf(m, k) { return m.params.find(p => p.k === k); }
function resetModule(m, obj) {
  const d = defaultsOf(m), b = bucket(m, obj);
  for (const k in d) if (k !== 'Enabled') b[k] = d[k];
  changed(true);
}
function isDefault(m, p, obj) { return JSON.stringify(get(m, p.k, obj)) === JSON.stringify(p.d); }

// A value as the conditions see it: choices by name, Game rendering path as Forward.
function readRef(ref, m, obj) {
  if (ref === '$type') { const o = obj && findObj(obj); return o ? o.type : ''; }
  let mod = m, key = ref;
  const dot = ref.indexOf('.');
  if (dot > 0) { mod = BYID[ref.slice(0, dot)]; key = ref.slice(dot + 1); obj = mod && mod.obj ? obj : null; }
  if (!mod) return undefined;
  const v = bucket(mod, obj)[key];
  const p = paramOf(mod, key);
  if (p && p.t === 'c') {
    const name = p.names[v];
    return mod.id === 'Camera' && key === 'RenderingPath' && name === 'Game' ? 'Forward' : name;
  }
  return v;
}
function when(expr, m, obj) {
  if (!expr) return true;
  return expr.split('&').every(term => {
    let not = false;
    if (term[0] === '!' && !/[=><]/.test(term)) { not = true; term = term.slice(1); }
    let mt = term.match(/^([\w.$]+)(!=|=|>|<)(.*)$/);
    let r;
    if (!mt) r = term.split('|').some(t => !!readRef(t, m, obj));
    else {
      const v = readRef(mt[1], m, obj), alts = mt[3].split('|');
      if (mt[2] === '=') r = alts.some(a => String(v) === a);
      else if (mt[2] === '!=') r = !alts.some(a => String(v) === a);
      else if (mt[2] === '>') r = Number(v) > Number(mt[3]);
      else r = Number(v) < Number(mt[3]);
    }
    return not ? !r : r;
  });
}
function findObj(id) { for (const k in S.objects) { const o = S.objects[k].find(x => x.id === id); if (o) return o; } return null; }

// Is a module doing something? Its switch, or an engine/type that is not Off/Game.
function active(m, obj) {
  if (m.sw != null) return !!get(m, 'Enabled', obj);
  for (const k of ['Engine', 'Type']) {
    const p = paramOf(m, k);
    if (p) return !['Off', 'Game'].includes(p.names[get(m, k, obj)]);
  }
  return null;
}
function modulesOf(tab, sub) {
  return MODULES.filter(m => m.tab === tab && !m.obj && (sub == null || m.sub === sub || (m.sub == null)));
}
function objKindOf(tab, sub) {
  if (tab === 'Lights' && ['Directional', 'Point', 'Spot'].includes(sub)) return 'light';
  if (tab === 'Reflections' && sub === 'Probes') return 'probe';
  return null;
}

// ------------------------------------------------------------------ presets (INI, like Core/Preset.cs)
function fmtNum(v) { return String(Math.round(v * 1e4) / 1e4); }
function writeValue(p, v) {
  if (p.t === 'f') return fmtNum(v);
  if (p.t === 'b') return v ? 'true' : 'false';
  if (p.t === 'c') return p.names[v];
  if (p.t === 'k') return v.toUpperCase();
  if (p.t === 'v') return v.map(fmtNum).join(', ');
  if (p.t === 'l') return v.join(', ');
  return String(v);
}
function writePreset(changedOnly) {
  const out = [];
  const section = (head, m, obj) => {
    const lines = [];
    if (m.sw != null && (!changedOnly || get(m, 'Enabled', obj) !== m.sw)) lines.push('Enabled = ' + (get(m, 'Enabled', obj) ? 'true' : 'false'));
    for (const p of m.params) {
      if (!p.k || p.cfg) continue;
      if (changedOnly && isDefault(m, p, obj)) continue;
      lines.push(p.k + ' = ' + writeValue(p, get(m, p.k, obj)));
    }
    if (lines.length || !changedOnly) out.push('[' + head + ']', ...lines, '');
  };
  for (const m of MODULES) {
    if (m.cfg) continue;
    if (m.obj) for (const ob of S.objects[m.obj]) section(m.id + ':' + ob.name, m, ob.id);
    else section(m.id, m, null);
  }
  return out.join('\n');
}
function readPreset(text) {
  resetAllKeepCfg();
  let m = null, obj = null;
  for (let line of text.split(/\r?\n/)) {
    line = line.trim();
    if (!line || line[0] === '#' || line[0] === ';') continue;
    if (line[0] === '[') {
      const head = line.slice(1, -1), c = head.indexOf(':');
      m = BYID[c < 0 ? head : head.slice(0, c)] || null; obj = null;
      if (m && m.obj) { const o = S.objects[m.obj].find(x => x.name === head.slice(c + 1)); obj = o ? o.id : null; if (!obj) m = null; }
      continue;
    }
    if (!m) continue;
    const eq = line.indexOf('='); if (eq < 0) continue;
    const k = line.slice(0, eq).trim(), t = line.slice(eq + 1).trim();
    if (k === 'Enabled') { bucket(m, obj).Enabled = t === 'true'; continue; }
    const p = paramOf(m, k); if (!p) continue;      // keys a build does not know are skipped
    let v;
    if (p.t === 'f') { v = parseFloat(t); if (isNaN(v)) continue; }
    else if (p.t === 'b') v = t === 'true';
    else if (p.t === 'c') { v = p.names.indexOf(t); if (v < 0) continue; }
    else if (p.t === 'k') v = /^#[0-9a-f]{6}$/i.test(t) ? t.toLowerCase() : p.d;
    else if (p.t === 'v') v = t.split(',').map(Number);
    else if (p.t === 'l') v = t ? t.split(',').map(s => s.trim()) : [];
    bucket(m, obj)[k] = v;
  }
  S.fold = {};
  changed(true);
}
function resetAllKeepCfg() {
  const keep = JSON.parse(JSON.stringify(S.vals.Interface));
  resetAll();
  S.vals.Interface = keep;
}

const SAMPLE_PRESETS = {
  'Soft Portrait': `[ColorGrading]\nTonemapper = AgX\nPostExposure = 0.3\nTemperature = 8\nVibrance = 15\n\n[DepthOfField]\nEnabled = true\nFocusDistance = 3.6\nAperture = 2\nFocalLength = 85\n\n[Bloom]\nIntensity = 1.6\nThreshold = 0.9\n\n[Vignette]\nEnabled = true\nIntensity = 0.28\n\n[Grain]\nEnabled = true\nIntensity = 0.18\n`,
  'Rainy Evening': `[Sky]\nType = AIO Sky\n\n[Light:Main Light]\nColor = #FFB27A\nIntensity = 0.7\nVerticalRotation = 12\n\n[Rain]\nEnabled = true\nWetness = 0.85\n\n[LensDrops]\nEnabled = true\n\n[AtmosphericFog]\nEnabled = true\nDensity = 0.25\n\n[ColorGrading]\nTemperature = -18\nContrast = 12\nSaturation = -10\n\n[Camera]\nRenderingPath = Deferred\n`,
  'Snow Day': `[Sky]\nType = Procedural\n\n[Snow]\nEnabled = true\nAmount = 1.2\n\n[Camera]\nRenderingPath = Deferred\n\n[ColorGrading]\nTemperature = -12\nPostExposure = 0.4\n\n[Bloom]\nIntensity = 2\n`,
  'Retro TV': `[CRT]\nEnabled = true\n\n[ScanLineJitter]\nEnabled = true\nIntensity = 0.05\n\n[Grain]\nEnabled = true\nIntensity = 0.5\n\n[ColorGrading]\nSaturation = -25\nContrast = 20\n`,
};
const presets = {
  all() { return Object.assign({}, SAMPLE_PRESETS, store.get('presets', {})); },
  save(name, text) { const p = store.get('presets', {}); p[name] = text; store.set('presets', p); },
  remove(name) { const p = store.get('presets', {}); delete p[name]; store.set('presets', p); const hidden = store.get('hiddenSamples', []); if (SAMPLE_PRESETS[name]) { hidden.push(name); store.set('hiddenSamples', hidden); } },
  list() { const hidden = store.get('hiddenSamples', []); return Object.keys(this.all()).filter(n => !hidden.includes(n)).sort((a, b) => a.localeCompare(b)); },
};
S.defaultPreset = store.get('defaultPreset', '');

// ------------------------------------------------------------------ icons (Timeline's Icons.cs shapes)
const IC = {
  down: '<svg width="8" height="8" viewBox="0 0 8 8"><path d="M1 2.5l3 3 3-3" fill="none" stroke="currentColor" stroke-width="1.3"/></svg>',
  right: '<svg width="8" height="8" viewBox="0 0 8 8"><path d="M2.5 1l3 3-3 3" fill="none" stroke="currentColor" stroke-width="1.3"/></svg>',
  undo: '<svg width="11" height="11" viewBox="0 0 11 11"><path d="M3 4h4.5a2.5 2.5 0 010 5H5" fill="none" stroke="currentColor" stroke-width="1.3"/><path d="M4.6 1.6L2 4l2.6 2.4" fill="none" stroke="currentColor" stroke-width="1.3"/></svg>',
  close: '<svg width="9" height="9" viewBox="0 0 9 9"><path d="M1.5 1.5l6 6M7.5 1.5l-6 6" stroke="currentColor" stroke-width="1.4"/></svg>',
  check: '<svg width="11" height="11" viewBox="0 0 11 11"><path d="M2 5.8l2.3 2.3L9 3.2" fill="none" stroke="currentColor" stroke-width="1.6"/></svg>',
  eye: '<svg width="14" height="10" viewBox="0 0 14 10"><path d="M1 5s2.4-4 6-4 6 4 6 4-2.4 4-6 4-6-4-6-4z" fill="none" stroke="currentColor" stroke-width="1.3"/><circle cx="7" cy="5" r="1.8" fill="currentColor"/></svg>',
  eyeoff: '<svg width="14" height="10" viewBox="0 0 14 10"><path d="M1 5s2.4-4 6-4 6 4 6 4-2.4 4-6 4-6-4-6-4z" fill="none" stroke="currentColor" stroke-width="1.3"/><path d="M2 9L12 1" stroke="currentColor" stroke-width="1.4"/></svg>',
  search: '<svg width="11" height="11" viewBox="0 0 11 11"><circle cx="4.6" cy="4.6" r="3.3" fill="none" stroke="currentColor" stroke-width="1.3"/><path d="M7 7l3 3" stroke="currentColor" stroke-width="1.4"/></svg>',
  dir: '<svg width="11" height="11" viewBox="0 0 11 11"><circle cx="5.5" cy="5.5" r="2.2" fill="currentColor"/><path d="M5.5 0v2M5.5 9v2M0 5.5h2M9 5.5h2M1.6 1.6l1.4 1.4M8 8l1.4 1.4M1.6 9.4L3 8M8 3l1.4-1.4" stroke="currentColor" stroke-width="1.1"/></svg>',
  point: '<svg width="11" height="11" viewBox="0 0 11 11"><circle cx="5.5" cy="5.5" r="3.2" fill="none" stroke="currentColor" stroke-width="1.2"/><circle cx="5.5" cy="5.5" r="1.3" fill="currentColor"/></svg>',
  spot: '<svg width="11" height="11" viewBox="0 0 11 11"><path d="M3.5 1h4l2.5 9H1z" fill="none" stroke="currentColor" stroke-width="1.2"/></svg>',
  probe: '<svg width="11" height="11" viewBox="0 0 11 11"><circle cx="5.5" cy="5.5" r="4" fill="none" stroke="currentColor" stroke-width="1.2"/><path d="M3.3 4.3a2.6 2.6 0 012.2-1.4" fill="none" stroke="currentColor" stroke-width="1.2"/></svg>',
};

// ------------------------------------------------------------------ window
let win, pageEl, railEl, tipEl, menuEl;
let renderQueued = false;

function buildWindow(host) {
  host.insertAdjacentHTML('beforeend', `
    <div class="win" id="win" style="width:${RAIL_W + PAGE_W}px">
      <div class="head" id="whead">
        <b>Post Processing</b><span class="ver">v${VERSION}</span><span class="sp"></span>
        <span class="fb" data-act="search" data-tip="Find a setting by name">${IC.search}</span>
        <span class="fb" data-act="bypass" id="eyebtn"></span>
        <span class="fb" data-act="close" data-tip="Close (F7 opens it again)">${IC.close}</span>
      </div>
      <div class="rail" id="rail"></div>
      <div class="viewport" id="viewport"><div class="page" id="page"></div></div>
      <div class="ring"></div>
      <div id="menu" class="menu" hidden></div>
    </div>
    <div class="tip" id="tip" hidden></div>`);
  win = $('win'); pageEl = $('page'); railEl = $('rail'); tipEl = $('tip'); menuEl = $('menu');
  win.style.left = S.winX + 'px'; win.style.top = S.winY + 'px';
  wireWindow();
  render();
}

function queueRender() {
  if (renderQueued) return;
  renderQueued = true;
  requestAnimationFrame(() => { renderQueued = false; render(); });
}

function render() {
  if (!win) return;
  win.hidden = !S.visible;
  win.classList.toggle('clean', S.look === 'clean');
  const eye = $('eyebtn');
  eye.innerHTML = S.bypass ? IC.eyeoff : IC.eye;
  eye.classList.toggle('on', S.bypass);
  eye.dataset.tip = S.bypass ? 'Showing the game\'s own post-processing. Click to switch back.' : 'Click to compare with the game\'s own post-processing (Ctrl+F7).';
  renderRail();
  const vp = $('viewport'), top = vp.scrollTop;
  pageEl.innerHTML = S.search != null ? searchPage() : S.tab === 'Presets' ? presetsPage() : tabPage();
  vp.scrollTop = top;
  sizeWindow();
  const f = pageEl.querySelector('#searchfld');
  if (f && document.activeElement !== f && S.searchFocus) { f.focus(); f.setSelectionRange(f.value.length, f.value.length); S.searchFocus = false; }
}

function sizeWindow() {
  const room = win.parentElement.clientHeight - S.winY - 16;
  win.style.height = 'auto';
  const wanted = Math.max(pageEl.scrollHeight, railEl.scrollHeight) + HEAD_H;
  win.style.height = Math.min(Math.max(wanted, 220), room) + 'px';
}

function renderRail() {
  let h = '<div class="list">';
  for (const t of TABS) {
    const on = S.tab === t.id && S.search == null;
    const mods = MODULES.filter(m => m.tab === t.id);
    const live = !on && mods.some(m => m.obj ? false : active(m));
    h += `<div class="tab${on ? ' on' : ''}" data-tab="${esc(t.id)}"><i class="bar"></i><span>${esc(t.short || t.id)}</span>${live ? '<i class="dot"></i>' : ''}</div>`;
    if (on && t.subs) {
      for (const s of t.subs) {
        const sOn = S.sub[t.id] === s;
        const kind = objKindOf(t.id, s);
        const run = kind ? S.objects[kind].some(o => o.on && (kind !== 'light' || o.type === s))
          : MODULES.some(m => m.tab === t.id && m.sub === s && !m.obj && active(m));
        const icon = kind === 'light' ? IC[s === 'Directional' ? 'dir' : s.toLowerCase()] : '';
        h += `<div class="sub${sOn ? ' on' : ''}" data-sub="${esc(s)}">${icon ? `<span class="si">${icon}</span>` : ''}<span>${esc(s)}</span>${run ? '<i class="dot"></i>' : ''}</div>`;
      }
    }
  }
  railEl.innerHTML = h + '</div>';
}

// ---- pages
function tabPage() {
  const tab = S.tab, sub = S.sub[tab];
  const t = TABS.find(x => x.id === tab);
  let h = '';
  const kind = t.subs ? objKindOf(tab, sub) : null;
  if (kind) h += objectList(kind, kind === 'light' ? sub : null);
  const mods = kind
    ? MODULES.filter(m => m.obj === kind).concat(modulesOf(tab, null).filter(m => m.sub === sub))
    : MODULES.filter(m => m.tab === tab && !m.obj && (!t.subs || m.sub === sub));
  const obj = kind ? S.selected[kind] : null;
  const objOk = obj && S.objects[kind].some(o => o.id === obj && (kind !== 'light' || o.type === sub));
  let first = !kind;
  for (const m of mods) {
    const o = m.obj ? obj : null;
    if (m.obj && !objOk) continue;
    if (m.w && !when(m.w, m, o)) continue;
    if (!first) h += '<div class="sep"></div>';
    first = false;
    h += section(m, o);
  }
  if (kind && !objOk) h += `<div class="note">Select a ${kind === 'light' ? sub.toLowerCase() + ' light' : 'probe'} above.</div>`;
  return h;
}

function objectList(kind, type) {
  const list = S.objects[kind].filter(o => !type || o.type === type);
  let h = cap(kind === 'light' ? type + ' lights' : 'Probes in the scene');
  if (!list.length) return h + '<div class="note">None in this scene. Add one from Studio\'s Add menu.</div>';
  if (!list.some(o => o.id === S.selected[kind])) S.selected[kind] = list[0].id;
  for (const o of list) {
    const sel = o.id === S.selected[kind];
    h += `<div class="orow${sel ? ' on' : ''}" data-obj="${o.id}" data-kind="${kind}">
      <span class="cbx${o.on ? ' on' : ''}" data-osw="${o.id}" data-tip="Turn ${esc(o.name)} on or off">${o.on ? IC.check : ''}</span>
      <span class="oname">${esc(o.name)}</span>${sel && S.look !== 'clean' ? '<span class="osel">editing</span>' : ''}</div>`;
  }
  const cur = list.find(o => o.id === S.selected[kind]);
  if (cur && !cur.on) h += `<div class="note">${esc(cur.name)} is switched off. Its settings are kept.</div>`;
  return h + '<div class="sep"></div>';
}

function section(m, obj) {
  const on = m.sw == null ? true : !!get(m, 'Enabled', obj);
  const folded = S.fold[m.id] != null ? S.fold[m.id] : (m.sw != null && !on);
  let h = `<div class="sect${on ? '' : ' off'}" data-m="${m.id}">`;
  h += `<div class="shead" data-fold="${m.id}"><span class="chev">${folded ? IC.right : IC.down}</span><b>${esc(m.name)}</b><span class="sp"></span>`;
  h += `<span class="fb rst${moduleChanged(m, obj) ? ' chg' : ''}" data-reset="${m.id}" data-o="${obj || ''}" data-tip="Reset ${esc(m.name)} to its defaults">${IC.undo}</span>`;
  if (m.sw != null) h += `<span class="cbx${on ? ' on' : ''}" data-m="${m.id}" data-k="Enabled" data-o="${obj || ''}" data-tip="Turn ${esc(m.name)} on or off">${on ? IC.check : ''}</span>`;
  h += '</div>';
  if (!folded) {
    h += '<div class="body">';
    let advCount = 0, rows = '', advRows = '';
    for (const p of m.params) {
      if (p.w && !when(p.w, m, obj)) continue;
      const r = row(m, p, obj);
      if (p.adv) { advCount += p.t !== 'h' && p.t !== 'n' ? 1 : 0; advRows += r; } else rows += r;
    }
    h += rows;
    if (advCount) {
      const open = !!S.adv[m.id];
      h += `<div class="more" data-adv="${m.id}"><span class="chev">${open ? IC.down : IC.right}</span>More settings<span class="cnt">${advCount}</span></div>`;
      if (open) h += `<div class="advbody">${advRows}</div>`;
    }
    h += '</div>';
  }
  return h + '</div>';
}

function row(m, p, obj) {
  const da = `data-m="${m.id}" data-k="${p.k || ''}" data-o="${obj || ''}"`;
  const tip = p.tip ? esc(p.tip) + '&#10;' : '';
  const lbl = p.k ? `<span class="lbl${!p.cfg && !isDefault(m, p, obj) ? ' mod' : ''}" ${da} data-tip="${tip}Double-click to reset.">${esc(labelOf(p))}</span>` : '';
  const v = p.k ? get(m, p.k, obj) : null;
  switch (p.t) {
    case 'h': return cap(p.text, true);
    case 'n': return `<div class="note${p.w ? ' warn' : ''}">${esc(p.text)}</div>`;
    case 'a': return `<div class="line"><span class="btn" data-actbtn="${esc(p.label)}" data-tip="${esc(p.tip || '')}">${esc(p.label)}</span></div>`;
    case 'f': {
      if (S.look === 'clean') { const a = barArt(p, v); return `<div class="line">${lbl}<span class="sb" ${da}><i class="sbf" style="left:${a.left}%;width:${a.width}%"></i><i class="sbk" style="left:${a.t}%"></i><span class="sbv">${fmt(v, p.f)}</span></span></div>`; }
      const t = clamp((v - p.min) / (p.max - p.min), 0, 1);
      return `<div class="line">${lbl}<span class="sl" ${da}><i class="tr"></i><i class="fill" style="width:calc(${t * 100}% - ${t * 12 - 6}px)"></i><i class="th" style="left:calc(${t * 100}% - ${t * 12}px)"></i></span><input autocomplete="off" class="fld num" ${da} value="${fmt(v, p.f)}" spellcheck="false"></div>`;
    }
    case 'b': return `<div class="line">${lbl}<span class="sp"></span><span class="cbx${v ? ' on' : ''}" ${da}>${v ? IC.check : ''}</span></div>`;
    case 'c': {
      const seg = p.names.length <= 4 && p.names.join('').length <= 26;
      if (seg) return `<div class="line">${lbl}<span class="segw">${p.names.map((n, i) => `<span class="seg${i === v ? ' on' : ''}" ${da} data-i="${i}">${esc(n)}</span>`).join('')}</span></div>`;
      return `<div class="line">${lbl}<span class="dd" ${da}><span>${esc(p.names[v])}</span>${IC.down}</span></div>`;
    }
    case 'k': if (S.look === 'clean') return `<div class="line">${lbl}<span class="swb" ${da} style="background:${v}"><span class="swh" style="color:${inkOn(v)}">${v.toUpperCase()}</span></span></div>`;
      return `<div class="line">${lbl}<span class="sw" ${da} style="background:${v}"></span><input autocomplete="off" class="fld hex" ${da} value="${v.toUpperCase()}" spellcheck="false"></div>`;
    case 'v': return `<div class="line">${lbl}${v.map((x, i) => `<label class="vf"><small>${'XYZW'[i]}</small><input autocomplete="off" class="fld vec" ${da} data-i="${i}" value="${fmtNum(x)}" spellcheck="false"></label>`).join('')}</div>`;
    case 'l': {
      const txt = v.length === 0 ? 'Nothing' : v.length >= LAYERS.length ? 'Everything' : v.length <= 2 ? v.join(', ') : v.slice(0, 2).join(', ') + ' +' + (v.length - 2);
      return `<div class="line">${lbl}<span class="dd" ${da} data-layers="1"><span>${esc(txt)}</span>${IC.down}</span></div>`;
    }
  }
  return '';
}
function fmt(v, f) { const d = f.indexOf('.'); return Number(v).toFixed(d < 0 ? 0 : f.length - d - 1); }
function track(text) { return esc(text.split('').join(' ').replace(/ {3}/g, '  ')); }
// A group caption: letter-spaced capitals in the classic look, a quiet word and a rule in the clean one.
function cap(text, inner) {
  if (S.look === 'clean') return `<div class="cap2${inner ? ' in' : ''}"><span>${esc(text.charAt(0).toUpperCase() + text.slice(1).toLowerCase())}</span></div>`;
  return `<div class="cap${inner ? ' in' : ''}">${track(text.toUpperCase())}</div>`;
}
function moduleChanged(m, obj) { return m.params.some(p => p.k && !p.cfg && !isDefault(m, p, obj)); }
// The clean slider: one bar, filled from zero (or from the left), with the value written inside.
function barArt(p, v) {
  const t = clamp((v - p.min) / (p.max - p.min), 0, 1);
  const z = p.min < 0 && p.max > 0 ? (0 - p.min) / (p.max - p.min) : 0;
  return { left: Math.min(z, t) * 100, width: Math.abs(t - z) * 100, t: t * 100 };
}
function inkOn(hex) { const [r, g, b] = hex2rgb(hex); return r * 0.299 + g * 0.587 + b * 0.114 > 140 ? '#1B1D21' : '#E4E7EC'; }

function presetsPage() {
  let h = `${cap('Save current look')}
    <div class="line"><input autocomplete="off" class="fld grow" id="pname" placeholder="Preset name" spellcheck="false"><span class="btn w64" data-preset-save="1" data-tip="Save the current look under this name. An existing preset of that name is replaced.">Save</span></div>`;
  const names = presets.list();
  h += cap('Presets');
  if (names.length > 6) h += `<div class="line"><input autocomplete="off" class="fld grow" id="pfilter" placeholder="Filter presets" spellcheck="false" value="${esc(S.pfilter || '')}"></div>`;
  if (!names.length) h += '<div class="note">No presets yet. Save the current look above.</div>';
  for (const n of names) {
    if (S.pfilter && !n.toLowerCase().includes(S.pfilter.toLowerCase())) continue;
    const def = S.defaultPreset === n, armed = S.armed === n;
    h += `<div class="prow" data-load="${esc(n)}" data-tip="Load ${esc(n)}"><span class="pname">${esc(n)}</span>
      <span class="fb${def ? ' acc' : ''}" data-default="${esc(n)}" data-tip="${def ? 'The default. Click to go back to the built-in values.' : 'Make this the default'}">${IC.check}</span>
      <span class="fb${armed ? ' red' : ''}" data-del="${esc(n)}" data-tip="${armed ? 'Click again to delete ' + esc(n) : 'Delete'}">${IC.close}</span></div>`;
  }
  h += `${cap('Default')}<div class="note">${S.defaultPreset ? '"' + esc(S.defaultPreset) + '" loads at startup and for scenes without a look of their own.' : 'None: the built-in values load at startup and for scenes without a look of their own. Tick a preset above to make it the default.'}</div>
    <div class="line"><span class="btn" data-reset-all="1" data-tip="Set every value back to the plugin's built-in default.">Reset to defaults</span><span class="btn" data-actbtn="Open folder" data-tip="BepInEx\\config\\HS2PostProcessing\\Presets">Open folder</span></div>
    <div class="note">In Studio the look is also saved with the scene.</div>`;
  return h;
}

function searchPage() {
  const q = S.search.trim().toLowerCase();
  let h = `<div class="line srch">${IC.search}<input autocomplete="off" class="fld grow" id="searchfld" placeholder="Find a setting" spellcheck="false" value="${esc(S.search)}"><span class="fb" data-act="search" data-tip="Close search">${IC.close}</span></div>`;
  if (q.length < 2) return h + '<div class="note">Type two letters or more. Every tab is searched; click a heading to go there.</div>';
  let hits = 0;
  for (const m of MODULES) {
    if (m.obj) continue;
    const mHit = m.name.toLowerCase().includes(q);
    const all = m.params.filter(p => p.k && (mHit || labelOf(p).toLowerCase().includes(q) || p.k.toLowerCase().includes(q)));
    if (!all.length) continue;
    // Only what the module shows with its current choices; the rest is counted, not listed.
    const ps = all.filter(p => !p.w || when(p.w, m, null)), hidden = all.length - ps.length;
    hits += all.length;
    h += `<div class="hit" data-go="${m.id}">${esc(m.tab)}${m.sub ? ' › ' + esc(m.sub) : ''} › <b>${esc(m.name)}</b></div>`;
    for (const p of ps.slice(0, 12)) h += row(m, p, null);
    if (ps.length > 12) h += `<div class="note">${ps.length - 12} more in ${esc(m.name)}.</div>`;
    if (hidden) h += `<div class="note">${hidden} more appear with other choices in ${esc(m.name)}.</div>`;
    if (hits > 60) break;
  }
  return h + (hits ? '' : '<div class="note">Nothing matches.</div>');
}

// ------------------------------------------------------------------ interaction
function ctx(el) {
  const m = BYID[el.dataset.m];
  return { m, k: el.dataset.k, obj: el.dataset.o || null, p: m && paramOf(m, el.dataset.k) };
}
function setFromSlider(el, e) {
  const { m, k, obj, p } = ctx(el);
  const r = el.getBoundingClientRect(), scale = r.width / el.offsetWidth;
  const t = clamp((e.clientX - r.left - 6 * scale) / Math.max(1, r.width - 12 * scale), 0, 1);
  const d = p.f.indexOf('.'), places = d < 0 ? 0 : p.f.length - d - 1;
  const v = +(p.min + (p.max - p.min) * t).toFixed(places);
  if (v === get(m, k, obj)) return;
  bucket(m, obj)[k] = v;
  // Move the art and the number now; rebuild the page (conditions) when the drag ends.
  el.querySelector('.fill').style.width = `calc(${t * 100}% - ${t * 12 - 6}px)`;
  el.querySelector('.th').style.left = `calc(${t * 100}% - ${t * 12}px)`;
  const f = el.parentElement.querySelector('.fld'); if (f) f.value = fmt(v, p.f);
  changed(false);
}

function setFromBar(el, e) {
  const { m, k, obj, p } = ctx(el);
  const r = el.getBoundingClientRect();
  const t = clamp((e.clientX - r.left) / Math.max(1, r.width), 0, 1);
  const d = p.f.indexOf('.'), places = d < 0 ? 0 : p.f.length - d - 1;
  const v = +(p.min + (p.max - p.min) * t).toFixed(places);
  if (v === get(m, k, obj)) return;
  bucket(m, obj)[k] = v;
  const a = barArt(p, v), f = el.querySelector('.sbf');
  f.style.left = a.left + '%'; f.style.width = a.width + '%';
  el.querySelector('.sbk').style.left = a.t + '%';
  el.querySelector('.sbv').textContent = fmt(v, p.f);
  changed(false);
}
// A click on a bar without dragging types the value in place.
function editBar(el) {
  const { m, k, obj, p } = ctx(el);
  el.outerHTML = `<input autocomplete="off" class="fld num sbin" data-m="${m.id}" data-k="${k}" data-o="${obj || ''}" value="${fmt(get(m, k, obj), p.f)}" spellcheck="false">`;
  const f = pageEl.querySelector(`.sbin[data-m="${m.id}"][data-k="${k}"]`);
  if (f) { f.focus(); f.select(); }
}

function wireWindow() {
  let drag = null, bar = null;
  win.addEventListener('pointerdown', e => {
    const sb = e.target.closest('.sb');
    if (sb) { bar = { el: sb, x: e.clientX, moved: false }; sb.setPointerCapture(e.pointerId); e.preventDefault(); return; }
    const sl = e.target.closest('.sl');
    if (sl) { drag = sl; sl.setPointerCapture(e.pointerId); setFromSlider(sl, e); e.preventDefault(); return; }
    if (e.target.closest('#whead') && !e.target.closest('.fb')) {
      const sx = e.clientX, sy = e.clientY, ox = S.winX, oy = S.winY, sc = stageScale();
      const mv = ev => { S.winX = clamp(ox + (ev.clientX - sx) / sc, 40 - win.offsetWidth, win.parentElement.clientWidth - 40); S.winY = clamp(oy + (ev.clientY - sy) / sc, 0, win.parentElement.clientHeight - HEAD_H); win.style.left = S.winX + 'px'; win.style.top = S.winY + 'px'; };
      const up = () => { window.removeEventListener('pointermove', mv); window.removeEventListener('pointerup', up); sizeWindow(); };
      window.addEventListener('pointermove', mv); window.addEventListener('pointerup', up);
    }
  });
  win.addEventListener('pointermove', e => {
    if (drag) setFromSlider(drag, e);
    if (bar) { if (!bar.moved && Math.abs(e.clientX - bar.x) > 3) bar.moved = true; if (bar.moved) setFromBar(bar.el, e); }
  });
  const endDrag = () => {
    if (drag) { drag = null; changed(true); }
    if (bar) { const b = bar; bar = null; if (b.moved) changed(true); else editBar(b.el); }
  };
  win.addEventListener('pointerup', endDrag);
  win.addEventListener('pointercancel', endDrag);

  win.addEventListener('click', e => {
    const t = e.target;
    let el;
    if (!t.closest('#menu')) closeMenu();
    if ((el = t.closest('[data-act]'))) {
      const a = el.dataset.act;
      if (a === 'bypass') { S.bypass = !S.bypass; changed(true); }
      else if (a === 'close') { S.visible = false; changed(true); }
      else if (a === 'search') { S.search = S.search == null ? '' : null; S.searchFocus = true; render(); }
      return;
    }
    if ((el = t.closest('[data-tab]'))) { S.tab = el.dataset.tab; S.search = null; S.armed = null; $('viewport').scrollTop = 0; render(); return; }
    if ((el = t.closest('[data-sub]'))) { S.sub[S.tab] = el.dataset.sub; $('viewport').scrollTop = 0; render(); return; }
    if ((el = t.closest('[data-osw]'))) { const o = findObj(el.dataset.osw); o.on = !o.on; changed(true); return; }
    if ((el = t.closest('[data-obj]'))) { S.selected[el.dataset.kind] = el.dataset.obj; render(); return; }
    if ((el = t.closest('[data-reset]'))) { resetModule(BYID[el.dataset.reset], el.dataset.o || null); toast('Reset ' + BYID[el.dataset.reset].name); return; }
    if ((el = t.closest('.cbx[data-k]'))) { const c = ctx(el); set(c.m, c.k, !get(c.m, c.k, c.obj), c.obj); return; }
    if ((el = t.closest('[data-fold]'))) { const id = el.dataset.fold, m = BYID[id]; const cur = S.fold[id] != null ? S.fold[id] : (m.sw != null && !get(m, 'Enabled', m.obj ? S.selected[m.obj] : null)); S.fold[id] = !cur; render(); return; }
    if ((el = t.closest('[data-adv]'))) { S.adv[el.dataset.adv] = !S.adv[el.dataset.adv]; render(); return; }
    if ((el = t.closest('.seg'))) { const c = ctx(el); set(c.m, c.k, +el.dataset.i, c.obj); return; }
    if ((el = t.closest('.dd'))) { openMenu(el); return; }
    if ((el = t.closest('.sw, .swb'))) { openPicker(el); return; }
    if ((el = t.closest('[data-actbtn]'))) { toast(actionText(el.dataset.actbtn)); return; }
    if ((el = t.closest('[data-go]'))) { const m = BYID[el.dataset.go]; S.search = null; S.tab = m.tab; if (m.sub) S.sub[m.tab] = m.sub; S.fold[m.id] = false; render(); return; }
    if ((el = t.closest('[data-preset-save]'))) { savePreset(); return; }
    if ((el = t.closest('[data-default]'))) { e.stopPropagation(); S.defaultPreset = S.defaultPreset === el.dataset.default ? '' : el.dataset.default; store.set('defaultPreset', S.defaultPreset); render(); return; }
    if ((el = t.closest('[data-del]'))) {
      const n = el.dataset.del;
      if (S.armed === n && Date.now() - S.armedAt < 3000) { presets.remove(n); if (S.defaultPreset === n) { S.defaultPreset = ''; store.set('defaultPreset', ''); } S.armed = null; toast('Deleted ' + n); }
      else { S.armed = n; S.armedAt = Date.now(); setTimeout(() => { if (S.armed === n) { S.armed = null; render(); } }, 3000); }
      render(); return;
    }
    if ((el = t.closest('[data-load]'))) { readPreset(presets.all()[el.dataset.load]); toast('Loaded ' + el.dataset.load); return; }
    if ((el = t.closest('[data-reset-all]'))) { resetAllKeepCfg(); S.fold = {}; changed(true); toast('Every value is back to its default'); return; }
  });

  win.addEventListener('dblclick', e => {
    const el = e.target.closest('.lbl');
    if (!el) return;
    const c = ctx(el);
    if (c.p) set(c.m, c.k, Array.isArray(c.p.d) ? c.p.d.slice() : c.p.d, c.obj);
  });

  // Typed values commit on Enter or when the field loses focus, like InputField.onEndEdit.
  const commit = el => {
    const c = ctx(el); if (!c.p) return;
    const s = el.value.trim().replace(',', '.');
    if (el.classList.contains('num')) { const v = parseFloat(s); if (!isNaN(v)) set(c.m, c.k, v, c.obj); else render(); }
    else if (el.classList.contains('hex')) { const v = s.startsWith('#') ? s : '#' + s; if (/^#[0-9a-f]{6}$/i.test(v)) set(c.m, c.k, v.toLowerCase(), c.obj); else render(); }
    else if (el.classList.contains('vec')) { const v = parseFloat(s); const a = get(c.m, c.k, c.obj).slice(); if (!isNaN(v)) { a[+el.dataset.i] = v; set(c.m, c.k, a, c.obj); } else render(); }
  };
  win.addEventListener('keydown', e => {
    if (e.target.matches('.fld[data-k]') && e.key === 'Enter') { e.target.blur(); }
    if (e.target.matches('.sbin') && e.key === 'Escape') { render(); }
    if (e.target.id === 'pname' && e.key === 'Enter') savePreset();
    if (e.key === 'Escape' && S.search != null) { S.search = null; render(); }
    e.stopPropagation();
  });
  win.addEventListener('focusout', e => { if (e.target.matches('.fld[data-k]')) commit(e.target); });
  win.addEventListener('input', e => {
    if (e.target.id === 'searchfld') { S.search = e.target.value; S.searchFocus = true; render(); }
    if (e.target.id === 'pfilter') { S.pfilter = e.target.value; render(); const f = $('pfilter'); f.focus(); f.setSelectionRange(f.value.length, f.value.length); }
  });
  $('viewport').addEventListener('scroll', closeMenu);

  // Tooltips: after 0.45 s on the same element, next to the mouse, like the window's own.
  let tipFor = null, tipTimer = 0, lastXY = [0, 0];
  win.addEventListener('mousemove', e => {
    lastXY = [e.clientX, e.clientY];
    const el = e.target.closest('[data-tip]');
    if (el !== tipFor) {
      tipFor = el; tipEl.hidden = true; clearTimeout(tipTimer);
      if (el && el.dataset.tip) tipTimer = setTimeout(() => showTip(el.dataset.tip), 450);
    } else if (!tipEl.hidden) placeTip();
  });
  win.addEventListener('mouseleave', () => { tipFor = null; clearTimeout(tipTimer); tipEl.hidden = true; });
  function showTip(text) { tipEl.textContent = text; tipEl.hidden = false; placeTip(); }
  function placeTip() {
    const host = win.parentElement.getBoundingClientRect(), sc = stageScale();
    tipEl.style.left = ((lastXY[0] - host.left) / sc + 12) + 'px';
    tipEl.style.top = ((lastXY[1] - host.top) / sc + 16) + 'px';
  }
}

function savePreset() {
  const f = $('pname');
  const n = f.value.replace(/[\\/:*?"<>|]/g, '').trim();
  if (!n) { f.focus(); return; }
  presets.save(n, writePreset(true));
  const hidden = store.get('hiddenSamples', []).filter(x => x !== n); store.set('hiddenSamples', hidden);
  toast('Saved ' + n); render();
}

function actionText(label) {
  const map = {
    'Focus on selected object': 'In Studio: the object selected in the Workspace becomes the "DOF Target".',
    'Open folder': 'Opens BepInEx\\config\\HS2PostProcessing\\Presets in Explorer.',
    'Open Screenshot Manager': 'Opens the Screenshot Manager window.',
    'Open cubemap folder': 'Opens UserData\\Graphics\\Cubemaps in Explorer.',
  };
  return map[label] || 'In the game: "' + label + '".';
}

// ---- menus (choices with many entries, layer masks)
function openMenu(el) {
  const c = ctx(el);
  const wr = win.getBoundingClientRect(), r = el.getBoundingClientRect(), sc = stageScale();
  let h = '';
  if (el.dataset.layers) {
    const v = get(c.m, c.k, c.obj);
    h = `<div class="mi tools"><span data-lall="1">Everything</span><span data-lnone="1">Nothing</span></div>` +
      LAYERS.map(n => `<div class="mi" data-layer="${esc(n)}"><span class="cbx sm${v.includes(n) ? ' on' : ''}">${v.includes(n) ? IC.check : ''}</span>${esc(n)}</div>`).join('');
  } else {
    const v = get(c.m, c.k, c.obj);
    h = c.p.names.map((n, i) => `<div class="mi${i === v ? ' on' : ''}" data-pick="${i}">${esc(n)}</div>`).join('');
  }
  menuEl.innerHTML = h;
  menuEl.hidden = false;
  menuEl.style.width = (r.width / sc) + 'px';
  menuEl.style.left = ((r.left - wr.left) / sc) + 'px';
  const top = (r.bottom - wr.top) / sc + 2;
  menuEl.style.top = top + 'px';
  const over = top + menuEl.offsetHeight - win.offsetHeight + 4;
  if (over > 0) menuEl.style.top = Math.max(HEAD_H, (r.top - wr.top) / sc - menuEl.offsetHeight - 2) + 'px';
  menuEl.onclick = e => {
    e.stopPropagation();
    const pick = e.target.closest('[data-pick]'), lay = e.target.closest('[data-layer]');
    if (pick) { closeMenu(); set(c.m, c.k, +pick.dataset.pick, c.obj); }
    else if (lay) { const v = get(c.m, c.k, c.obj).slice(), n = lay.dataset.layer, i = v.indexOf(n); if (i < 0) v.push(n); else v.splice(i, 1); set(c.m, c.k, LAYERS.filter(x => v.includes(x)), c.obj); openMenu(pageEl.querySelector(`.dd[data-m="${c.m.id}"][data-k="${c.k}"]`)); }
    else if (e.target.closest('[data-lall]')) { set(c.m, c.k, LAYERS.slice(), c.obj); openMenu(pageEl.querySelector(`.dd[data-m="${c.m.id}"][data-k="${c.k}"]`)); }
    else if (e.target.closest('[data-lnone]')) { set(c.m, c.k, [], c.obj); openMenu(pageEl.querySelector(`.dd[data-m="${c.m.id}"][data-k="${c.k}"]`)); }
  };
}
function closeMenu() { if (menuEl && !menuEl.hidden) { menuEl.hidden = true; menuEl.onclick = null; } }

// ---- colour picker: saturation/value square, hue strip, hex
function hex2rgb(h) { const n = parseInt(h.slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; }
function rgb2hex(r, g, b) { return '#' + [r, g, b].map(x => clamp(Math.round(x), 0, 255).toString(16).padStart(2, '0')).join(''); }
function rgb2hsv(r, g, b) { r /= 255; g /= 255; b /= 255; const mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn; let h = 0; if (d) { h = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60; if (h < 0) h += 360; } return [h, mx ? d / mx : 0, mx]; }
function hsv2rgb(h, s, v) { const f = n => { const k = (n + h / 60) % 6; return v - v * s * Math.max(0, Math.min(k, 4 - k, 1)); }; return [f(5) * 255, f(3) * 255, f(1) * 255]; }
function openPicker(el) {
  const c = ctx(el);
  const wr = win.getBoundingClientRect(), r = el.getBoundingClientRect(), sc = stageScale();
  let [hh, ss, vv] = rgb2hsv(...hex2rgb(get(c.m, c.k, c.obj)));
  menuEl.innerHTML = `<div class="pick"><div class="sv" id="pk-sv"><i id="pk-dot"></i></div><div class="hue" id="pk-hue"><i id="pk-hb"></i></div>
    <div class="line"><span class="pkprev" id="pk-prev"></span><input autocomplete="off" class="fld grow" id="pk-hex" spellcheck="false"><span class="fb" id="pk-reset" data-tip="Default">${IC.undo}</span></div></div>`;
  menuEl.hidden = false;
  menuEl.style.width = '172px';
  menuEl.style.left = clamp((r.left - wr.left) / sc - 40, 4, win.offsetWidth - 176) + 'px';
  let top = (r.bottom - wr.top) / sc + 4;
  menuEl.style.top = top + 'px';
  if (top + menuEl.offsetHeight > win.offsetHeight) menuEl.style.top = Math.max(HEAD_H, (r.top - wr.top) / sc - menuEl.offsetHeight - 4) + 'px';
  const sv = $('pk-sv'), hue = $('pk-hue'), hexf = $('pk-hex');
  const paint = (write) => {
    sv.style.background = `linear-gradient(to top,#000,transparent),linear-gradient(to right,#fff,hsl(${hh},100%,50%))`;
    $('pk-dot').style.left = (ss * 100) + '%'; $('pk-dot').style.top = ((1 - vv) * 100) + '%';
    $('pk-hb').style.left = (hh / 360 * 100) + '%';
    const hx = rgb2hex(...hsv2rgb(hh, ss, vv));
    $('pk-prev').style.background = hx;
    if (document.activeElement !== hexf) hexf.value = hx.toUpperCase();
    if (write) { bucket(c.m, c.obj)[c.k] = hx; el.style.background = hx; const f = el.parentElement.querySelector('.hex'); if (f) f.value = hx.toUpperCase(); const sh = el.querySelector('.swh'); if (sh) { sh.textContent = hx.toUpperCase(); sh.style.color = inkOn(hx); } changed(false); }
  };
  const dragOn = (box, f) => box.addEventListener('pointerdown', e => {
    box.setPointerCapture(e.pointerId);
    const go = ev => { const b = box.getBoundingClientRect(); f(clamp((ev.clientX - b.left) / b.width, 0, 1), clamp((ev.clientY - b.top) / b.height, 0, 1)); paint(true); };
    go(e); box.onpointermove = go; box.onpointerup = () => { box.onpointermove = null; };
  });
  dragOn(sv, (x, y) => { ss = x; vv = 1 - y; });
  dragOn(hue, x => { hh = x * 359.9; });
  hexf.addEventListener('change', () => { const v = hexf.value.startsWith('#') ? hexf.value : '#' + hexf.value; if (/^#[0-9a-f]{6}$/i.test(v)) { [hh, ss, vv] = rgb2hsv(...hex2rgb(v)); paint(true); } });
  $('pk-reset').onclick = e => { e.stopPropagation(); [hh, ss, vv] = rgb2hsv(...hex2rgb(c.p.d)); paint(true); };
  menuEl.onclick = e => e.stopPropagation();
  paint(false);
}
document.addEventListener('pointerdown', e => {
  if (menuEl && !menuEl.hidden && !e.target.closest('#menu') && !e.target.closest('.dd') && !e.target.closest('.sw, .swb')) { const wasPicker = !!menuEl.querySelector('.pick'); closeMenu(); if (wasPicker) changed(true); }
});

// ---- small things
let toastTimer = 0;
function toast(text) {
  const t = $('toast'); if (!t) return;
  t.textContent = text; t.hidden = false;
  clearTimeout(toastTimer); toastTimer = setTimeout(() => { t.hidden = true; }, 2600);
}
let stageScale = () => 1;

// Ports Unity's com.unity.postprocessing package into this repo.
//
//   tar -xzf com.unity.postprocessing-3.0.3.tgz        (gives ./package)
//   node tools/port.js path/to/package
//
// It does three things, all of them reproducible from the package alone:
//
//  1. Runtime C# -> src/HS2PostProcessing/PostProcessing/Runtime, moved from the namespace
//     UnityEngine.Rendering.PostProcessing to HS2PostProcessing.Rendering. The game ships its own
//     PPv2 in an assembly that is loaded at the same time, so the fork must not share its type
//     names. Leaving the UnityEngine.Rendering.* namespace also loses the implicit lookup of
//     UnityEngine and UnityEngine.Rendering types, so those usings are added, along with aliases
//     for the three names (Object, Random, Debug) that would otherwise turn ambiguous with System.
//
//  2. The package itself -> unity/PPSBundle/Packages/com.unity.postprocessing, as an embedded
//     package. Its shaders #include each other through "Packages/com.unity.postprocessing/...",
//     so they only compile from that location. The folder is gitignored; this script recreates it.
//
//  3. PostProcessResources.asset -> src/HS2PostProcessing/ResourceMap.g.cs plus the list of assets
//     the bundle must contain (unity/PPSBundle/Assets/Editor/bundle_assets.txt). The .asset cannot
//     be shipped (see ResourceLoader.cs), so the field -> asset mapping is lifted out of it here,
//     resolving each GUID through the package's .meta files.

'use strict';
const fs = require('fs');
const path = require('path');

const pkg = path.resolve(process.argv[2] || 'package');
const root = path.resolve(__dirname, '..');
const patches = require('./patches');
const OLD_NS = 'UnityEngine.Rendering.PostProcessing';
const NEW_NS = 'HS2PostProcessing.Rendering';
const PKG_NAME = 'com.unity.postprocessing';

if (!fs.existsSync(path.join(pkg, 'package.json'))) {
  console.error('Not a package folder: ' + pkg);
  process.exit(1);
}
const version = JSON.parse(fs.readFileSync(path.join(pkg, 'package.json'), 'utf8')).version;

function walk(dir, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p, out); else out.push(p);
  }
  return out;
}

function rmrf(p) { if (fs.existsSync(p)) fs.rmSync(p, { recursive: true, force: true }); }

function copyTree(src, dst, skip) {
  for (const f of walk(src)) {
    const rel = path.relative(src, f);
    if (skip && skip(rel)) continue;
    const d = path.join(dst, rel);
    fs.mkdirSync(path.dirname(d), { recursive: true });
    fs.copyFileSync(f, d);
  }
}

// ---- 1. Runtime C# ---------------------------------------------------------------------------

const runtimeSrc = path.join(pkg, 'PostProcessing', 'Runtime');
const runtimeDst = path.join(root, 'src', 'HS2PostProcessing', 'PostProcessing', 'Runtime');
rmrf(runtimeDst);

let ported = 0;
for (const f of walk(runtimeSrc)) {
  if (!f.endsWith('.cs')) continue;
  let text = fs.readFileSync(f, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n');
  text = text.split(OLD_NS).join(NEW_NS);

  // Our fixes to the runtime (tools/patches.js). Each must match exactly once.
  const rel = path.relative(runtimeSrc, f).split(path.sep).join('/');
  for (const p of patches.filter(p => p.file === rel)) {
    const count = text.split(p.find).length - 1;
    if (count !== 1) {
      console.error('Patch "' + p.why + '" for ' + rel + ' matched ' + count + ' times, expected 1. Update tools/patches.js.');
      process.exit(1);
    }
    text = text.replace(p.find, () => p.replace);
    p.applied = true;
  }

  // Names the original resolved through its enclosing UnityEngine.Rendering namespace:
  // "Rendering.TextureDimension" and the namespace-scoped "using SceneManagement;".
  text = text.replace(/(^|[^\w.])Rendering\.(?=[A-Z])/gm, '$1UnityEngine.Rendering.');
  text = text.replace(/^(\s+)using SceneManagement;/m, '$1using UnityEngine.SceneManagement;');
  // Spelled out rather than aliased: the game's Assembly-CSharp declares a global Debug class, and an
  // alias of the same name is a compile error (CS0576) once the plugin references it.
  text = text.replace(/(^|[^\w.])Debug\./gm, '$1UnityEngine.Debug.');

  // Usings that are actually compiled: those before the namespace and outside any #if block
  // (several files import UnityEngine only under #if UNITY_EDITOR).
  const lines = text.split('\n');
  let nsLine = lines.findIndex(l => /^\s*namespace\b/.test(l));
  if (nsLine < 0) nsLine = lines.length;
  const active = [];
  let depth = 0;
  for (let i = 0; i < nsLine; i++) {
    if (/^\s*#if\b/.test(lines[i])) depth++;
    else if (/^\s*#endif\b/.test(lines[i])) depth--;
    else if (depth === 0) active.push(lines[i].trim());
  }
  const has = re => active.some(l => re.test(l));

  const extra = [];
  if (!has(/^using UnityEngine;$/)) extra.push('using UnityEngine;');
  if (!has(/^using UnityEngine\.Rendering;$/)) extra.push('using UnityEngine.Rendering;');
  if (/\bObject\b/.test(text) && !has(/^using Object\s*=/)) extra.push('using Object = UnityEngine.Object;');
  if (/\bRandom\./.test(text) && !has(/^using Random\s*=/)) extra.push('using Random = UnityEngine.Random;');

  if (extra.length) {
    // Directly above the namespace, which is after every #if/#endif block of usings.
    lines.splice(nsLine, 0, ...extra, '');
    text = lines.join('\n');
  }

  const dst = path.join(runtimeDst, path.relative(runtimeSrc, f));
  fs.mkdirSync(path.dirname(dst), { recursive: true });
  fs.writeFileSync(dst, text);
  ported++;
}
const missed = patches.filter(p => !p.applied);
if (missed.length) {
  console.error('Patches for files that no longer exist: ' + missed.map(p => p.file + ' (' + p.why + ')').join(', '));
  process.exit(1);
}

// Larger changes are unified diffs in tools/patches (FSR3 upscaling), against the runtime as ported
// and patched above. git apply refuses a diff whose context no longer matches, which is the point.
const diffDir = path.join(__dirname, 'patches');
for (const d of (fs.existsSync(diffDir) ? fs.readdirSync(diffDir) : []).filter(f => f.endsWith('.diff')).sort()) {
  try {
    require('child_process').execFileSync('git', ['-c', 'core.autocrlf=false', 'apply', '--whitespace=nowarn', path.join(diffDir, d)], { cwd: root, stdio: 'pipe' });
  } catch (e) {
    console.error('tools/patches/' + d + ' no longer applies:\n' + e.stderr);
    process.exit(1);
  }
}
fs.copyFileSync(path.join(pkg, 'LICENSE.md'), path.join(root, 'src', 'HS2PostProcessing', 'PostProcessing', 'LICENSE.md'));

// ---- 2. Embedded package for the bundle project ----------------------------------------------

const embedded = path.join(root, 'unity', 'PPSBundle', 'Packages', PKG_NAME);
rmrf(embedded);
copyTree(pkg, embedded, rel => rel.startsWith('Tests') || rel.startsWith('Documentation~'));

// ---- 3. Resource map -------------------------------------------------------------------------

const guidToPath = {};
for (const f of walk(pkg)) {
  if (!f.endsWith('.meta')) continue;
  const m = /^guid:\s*([0-9a-f]{32})/m.exec(fs.readFileSync(f, 'utf8'));
  if (m) guidToPath[m[1]] = 'Packages/' + PKG_NAME + '/' + path.relative(pkg, f.slice(0, -5)).split(path.sep).join('/');
}

// Unity wraps long flow mappings ("{fileID: ..., guid: ...,\n      type: 3}"), so rejoin any line
// that opens a brace it does not close before parsing line by line.
const assetYaml = fs.readFileSync(path.join(pkg, 'PostProcessing', 'PostProcessResources.asset'), 'utf8')
  .replace(/\r/g, '')
  .replace(/\{[^}\n]*\n[^}]*\}/g, s => s.replace(/\n\s*/g, ' '));
const typeOf = p => p.endsWith('.shader') ? 'Shader' : p.endsWith('.compute') ? 'ComputeShader' : 'Texture2D';

// The .asset is flat enough to read line by line: top-level fields at 2 spaces, nested struct
// fields at 4, array items as "- {guid}" under their field.
const fields = [];          // { group, name, array, paths[] }
let group = null, current = null;
for (const line of assetYaml.split('\n')) {
  let m;
  if ((m = /^  (\w+):\s*$/.exec(line))) {
    current = { group: null, name: m[1], array: true, paths: [] };
    group = m[1];
    fields.push(current);
  } else if ((m = /^  - \{.*guid: ([0-9a-f]{32})/.exec(line)) && current && current.group === null) {
    current.paths.push(guidToPath[m[1]]);
  } else if ((m = /^    (\w+): \{(.*)\}\s*$/.exec(line))) {
    const g = /guid: ([0-9a-f]{32})/.exec(m[2]);
    fields.push({ group, name: m[1], array: false, paths: g ? [guidToPath[g[1]]] : [] });
  } else if ((m = /^  (\w+): \{(.*)\}\s*$/.exec(line))) {
    const g = /guid: ([0-9a-f]{32})/.exec(m[2]);
    fields.push({ group: null, name: m[1], array: false, paths: g ? [guidToPath[g[1]]] : [] });
    group = null;
  }
}

const groupClass = { shaders: 'Shaders', computeShaders: 'ComputeShaders', smaaLuts: 'SMAALuts' };
const bundleAssets = new Set();
const code = [];
code.push('// <auto-generated> by tools/port.js from ' + PKG_NAME + ' ' + version + '/PostProcessing/PostProcessResources.asset. Do not edit. </auto-generated>');
code.push('using HS2PostProcessing.Rendering;');
code.push('using UnityEngine;');
code.push('');
code.push('namespace HS2PostProcessing');
code.push('{');
code.push('    internal static partial class ResourceLoader');
code.push('    {');
code.push('        private static int Fill(PostProcessResources r)');
code.push('        {');
code.push('            int m = 0;');
const groupsDone = new Set();
let unresolved = 0;
for (const f of fields) {
  if (f.name.startsWith('m_')) continue;           // Unity's own header (m_Script, m_GameObject...)
  if (f.group && !(f.group in groupClass)) continue;
  if (f.array && f.paths.length === 0) continue;   // a nested group's header line
  if (f.paths.some(p => !p)) { unresolved++; continue; }
  // Our own version of this resource (tools/patches.js), shipped from unity/PPSBundle/Assets.
  const override = patches.resourceOverrides[(f.group ? f.group + '.' : '') + f.name];
  if (override) f.paths = [override];
  f.paths.forEach(p => bundleAssets.add(p));
  if (f.group && !groupsDone.has(f.group)) {
    code.push('            r.' + f.group + ' = new PostProcessResources.' + groupClass[f.group] + '();');
    groupsDone.add(f.group);
  }
  const target = 'r.' + (f.group ? f.group + '.' : '') + f.name;
  if (f.array) {
    code.push('            ' + target + ' = new Texture2D[]');
    code.push('            {');
    for (const p of f.paths) code.push('                Get<Texture2D>("' + p + '", ref m),');
    code.push('            };');
  } else if (f.paths.length) {
    code.push('            ' + target + ' = Get<' + typeOf(f.paths[0]) + '>("' + f.paths[0] + '", ref m);');
  }
}
code.push('            return m;');
code.push('        }');
code.push('    }');
code.push('}');
fs.writeFileSync(path.join(root, 'src', 'HS2PostProcessing', 'ResourceMap.g.cs'), code.join('\n') + '\n');

(patches.extraBundleAssets || []).forEach(p => bundleAssets.add(p));
const listFile = path.join(root, 'unity', 'PPSBundle', 'Assets', 'Editor', 'bundle_assets.txt');
fs.mkdirSync(path.dirname(listFile), { recursive: true });
fs.writeFileSync(listFile, [...bundleAssets].sort().join('\n') + '\n');

console.log(PKG_NAME + ' ' + version + ': ported ' + ported + ' runtime files, ' +
  bundleAssets.size + ' bundle assets' + (unresolved ? ', ' + unresolved + ' UNRESOLVED fields' : '') + '.');

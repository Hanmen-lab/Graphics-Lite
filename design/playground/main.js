// The page: the stage and its controls, the camera, the tables and the preset text.
'use strict';
(function () {
  const wrap = $('wrap'), stage = $('stage'), scaler = $('scaler'), rig = $('rig'), canvas = $('scene');
  let zoom = store.get('zoom', 'fit'), quality = store.get('quality', 'auto'), scale = 1;

  // ---- language
  function setLang(l) {
    wrap.classList.toggle('en', l === 'en');
    document.documentElement.lang = l;
    $('lang-vi').setAttribute('aria-pressed', l === 'vi'); $('lang-en').setAttribute('aria-pressed', l === 'en');
    store.set('lang', l);
  }
  document.querySelectorAll('[data-lang]').forEach(b => b.addEventListener('click', () => setLang(b.dataset.lang)));
  setLang(store.get('lang', 'vi'));

  // ---- stage size
  function fit() {
    const room = stage.clientWidth - 28;
    scale = zoom === 'fit' ? Math.min(1, room / 1280) : 1;
    rig.style.transform = `scale(${scale})`;
    scaler.style.width = 1280 * scale + 'px';
    scaler.style.height = 720 * scale + 'px';
    document.querySelectorAll('[data-zoom]').forEach(b => b.setAttribute('aria-pressed', b.dataset.zoom === zoom));
  }
  stageScale = () => scale;
  document.querySelectorAll('[data-zoom]').forEach(b => b.addEventListener('click', () => { zoom = b.dataset.zoom; store.set('zoom', zoom); fit(); }));
  window.addEventListener('resize', fit);
  fit();

  function setQuality(q) {
    quality = q; store.set('quality', q);
    R.quality = q === 'auto' ? R.quality : +q;
    document.querySelectorAll('[data-q]').forEach(b => b.setAttribute('aria-pressed', b.dataset.q === q));
  }
  document.querySelectorAll('[data-q]').forEach(b => b.addEventListener('click', () => setQuality(b.dataset.q)));
  setQuality(quality);

  // ---- the window
  buildWindow(rig);
  function setLook(l) {
    S.look = l; store.set('look', l);
    document.querySelectorAll('[data-look]').forEach(b => b.setAttribute('aria-pressed', b.dataset.look === l));
    render();
  }
  document.querySelectorAll('[data-look]').forEach(b => b.addEventListener('click', () => setLook(b.dataset.look)));
  setLook(S.look);
  $('reopen').addEventListener('click', () => { S.visible = true; changed(true); });

  // ---- the picture
  const err = initRenderer(canvas);
  if (err) rig.insertAdjacentHTML('beforeend', `<div class="glerr">${esc(err)}</div>`);

  let drag = null;
  canvas.addEventListener('pointerdown', e => { drag = { x: e.clientX, y: e.clientY }; canvas.setPointerCapture(e.pointerId); });
  canvas.addEventListener('pointermove', e => {
    if (!drag) return;
    const dx = (e.clientX - drag.x) / scale, dy = (e.clientY - drag.y) / scale;
    drag = { x: e.clientX, y: e.clientY };
    cam.yaw -= dx * 0.006; cam.pitch = clamp(cam.pitch + dy * 0.004, -0.15, 1.1);
    cam.vel = [dx / 1280 * 1.6, -dy / 720 * 1.6]; cam.moved = 4;
  });
  canvas.addEventListener('pointerup', () => { drag = null; });
  canvas.addEventListener('wheel', e => { e.preventDefault(); cam.dist = clamp(cam.dist * Math.exp(e.deltaY * 0.001), 1.4, 9); cam.moved = 4; }, { passive: false });

  // F7 and Ctrl+F7 while the mouse is over the picture, as the hotkeys only reach the game window.
  let over = false;
  rig.addEventListener('pointerenter', () => { over = true; });
  rig.addEventListener('pointerleave', () => { over = false; });
  document.addEventListener('keydown', e => {
    if (!over || e.key !== 'F7') return;
    e.preventDefault();
    if (e.ctrlKey) S.bypass = !S.bypass; else S.visible = !S.visible;
    changed(true);
  });

  // Draw while the picture is on screen. Auto quality halves the render size when frames are slow.
  let visible = true, slow = 0, fast = 0, fpsT = 0, fpsN = 0, fps = 0, prev = 0;
  new IntersectionObserver(es => { visible = es[0].isIntersecting; }).observe(rig);
  function tick(now) {
    requestAnimationFrame(tick);
    if (!visible || document.hidden || !R.ok) return;
    const ms = prev ? now - prev : 16; prev = now;
    drawFrame(now);
    fpsN++; if (now - fpsT > 500) { fps = Math.round(fpsN * 1000 / (now - fpsT)); fpsN = 0; fpsT = now; hud(); }
    if (quality === 'auto') {
      if (ms > 40) { slow++; fast = 0; } else if (ms < 20) { fast++; slow = 0; }
      if (slow > 45 && R.quality > 0.5) { R.quality = 0.5; slow = 0; }
      if (fast > 240 && R.quality < 1) { R.quality = 1; fast = 0; }
    }
  }
  function hud() {
    const W = Math.round(1280 * R.quality), H = Math.round(720 * R.quality), sc = internalScale();
    const mode = S.bypass ? 'Game' : val('AntiAliasing', 'Mode');
    $('hud').textContent = (sc > 1 ? `FSR3 ${Math.round(W / sc)}×${Math.round(H / sc)} → ${W}×${H}` : `${mode} ${W}×${H}`) + `  ${fps} fps`;
  }
  requestAnimationFrame(tick);

  // ---- tasks
  const ticks = store.get('tasks', {});
  document.querySelectorAll('#tasks input').forEach(cb => {
    cb.checked = !!ticks[cb.id];
    cb.closest('li').classList.toggle('done', cb.checked);
    cb.addEventListener('change', () => { ticks[cb.id] = cb.checked; store.set('tasks', ticks); cb.closest('li').classList.toggle('done', cb.checked); });
  });

  // ---- tables
  const chip = st => `<span class="chip ${st}">${{ done: '<span lang="vi">Chạy được</span><span lang="en">Works</span>', part: '<span lang="vi">Một phần</span><span lang="en">Partly</span>', port: '<span lang="vi">Cần port</span><span lang="en">To port</span>' }[st]}</span>`;
  const count = m => m.params.filter(p => p.k).length + (m.sw != null ? 1 : 0);
  $('modtable').innerHTML = MODULES.map(m => `<tr><td class="mono">${esc(m.id)}</td><td>${esc(m.tab)}${m.sub ? ' › ' + esc(m.sub) : m.obj ? ' › <i>' + (m.obj === 'light' ? 'each light' : 'each probe') + '</i>' : ''}</td><td>${esc(m.from || '')}</td><td class="num">${count(m)}</td><td>${chip(m.st)}</td></tr>`).join('');
  $('droptable').innerHTML = DROPPED.map(d => `<tr><td>${esc(d[0])}</td><td>${esc(d[1])}</td></tr>`).join('');
  const by = st => MODULES.filter(m => m.st === st).length;
  const total = MODULES.reduce((s, m) => s + count(m), 0);
  $('summary').innerHTML = `<span><b>${MODULES.length}</b> modules</span><span><b>${total}</b> <span lang="vi">setting</span><span lang="en">settings</span></span>` +
    `<span>${chip('done')} <b>${by('done')}</b></span><span>${chip('part')} <b>${by('part')}</b></span><span>${chip('port')} <b>${by('port')}</b></span>`;

  // ---- preset text
  let iniTimer = 0;
  function ini() { $('ini').textContent = writePreset($('ini-changed').checked) || '; Every value is at its default.'; }
  $('ini-changed').addEventListener('change', ini);
  $('ini-copy').addEventListener('click', () => {
    const text = $('ini').textContent;
    const done = () => toast('Copied the preset text');
    if (navigator.clipboard) navigator.clipboard.writeText(text).then(done, () => selectIni()); else selectIni();
  });
  function selectIni() { const r = document.createRange(); r.selectNodeContents($('ini')); const s = getSelection(); s.removeAllRanges(); s.addRange(r); }
  ini();

  onChange(structural => {
    if (structural) queueRender();
    resetHistory = true;
    $('reopen').hidden = S.visible;
    clearTimeout(iniTimer); iniTimer = setTimeout(ini, 150);
  });
})();

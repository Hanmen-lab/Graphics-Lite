// The sample picture: a raymarched courtyard drawn with WebGL2, then a post pass that follows the
// window's values. It approximates each effect so a change can be seen; it is not the plugin's look.
'use strict';

const GL_FAR = 1000;

// ------------------------------------------------------------------ reading the window's values
const val = (mod, k, obj) => { const m = BYID[mod]; const v = obj ? S.objVals[obj][mod][k] : S.vals[mod][k]; const p = paramOf(m, k); return p && p.t === 'c' ? p.names[v] : v; };
const on = (mod, obj) => !!(obj ? S.objVals[obj][mod].Enabled : S.vals[mod].Enabled);
const rgb = h => { const n = parseInt(h.slice(1), 16); return [((n >> 16) & 255) / 255, ((n >> 8) & 255) / 255, (n & 255) / 255].map(c => Math.pow(c, 2.2)); };
const mul = (a, s) => a.map(x => x * s);
const D2R = Math.PI / 180;
function dirFrom(el, az) { el *= D2R; az *= D2R; return [Math.cos(el) * Math.sin(az), Math.sin(el), Math.cos(el) * Math.cos(az)]; }
function norm(v) { const l = Math.hypot(...v) || 1; return v.map(x => x / l); }

const cam = { yaw: 0.12, pitch: 0.06, dist: 3.0, target: [0.15, 1.25, 0], moved: 0, vel: [0, 0], focus: 3.0 };
const LIGHT_POS = { L3: [-1.5, 0.9, 0.8], L4: [2.4, 3.2, 1.2] };
const HEAD = [0, 1.56, 0];

function camBasis() {
  const cp = Math.cos(cam.pitch), sp = Math.sin(cam.pitch);
  const pos = [cam.target[0] + cam.dist * Math.sin(cam.yaw) * cp, cam.target[1] + cam.dist * sp, cam.target[2] + cam.dist * Math.cos(cam.yaw) * cp];
  const fw = norm(cam.target.map((t, i) => t - pos[i]));
  const right = norm([-fw[2], 0, fw[0]]);
  const up = [right[1] * fw[2] - right[2] * fw[1], right[2] * fw[0] - right[0] * fw[2], right[0] * fw[1] - right[1] * fw[0]];
  return { pos, fw, right, up };
}

// Every uniform, by name. Arrays are colours or vectors (a vec4 slot each), numbers are packed four
// to a slot. Every name must be set on every call: the list is read once to lay out the slots.
function uniformValues(t) {
  const deferred = val('Camera', 'RenderingPath') === 'Deferred';
  const U = {};
  // ---- lights
  const L = id => S.objVals[id];
  const lit = id => findObj(id).on;
  const lcol = id => mul(rgb(L(id).Light.Color), L(id).Light.Intensity * (lit(id) ? 1 : 0));
  const shadowK = id => {
    const s = L(id).LightShadows, type = BYID.LightShadows.params[0].names[s.Type];
    if (type === 'None') return [0, 0, 0];
    let k = type === 'Hard' ? 64 : 14;
    if (type === 'Soft' && on('SoftShadows')) k = id === 'L1' ? 30 / (0.6 + S.vals.SoftShadows.Softness * 2.2) : 30 / (0.6 + s.Softness * 6);
    const res = BYID.LightShadows.params[3].names[s.Resolution];
    if (type === 'Hard') k *= ({ Quality: 1, '1K': 0.5, '2K': 0.8, '4K': 1.2, '8K': 1.5 })[res] || 1;
    return [1, s.Strength, k];
  };
  // The sun is the directional light marked "Is the Sun", else the main light.
  const sunId = S.objects.light.find(o => o.type === 'Directional' && L(o.id).Light.Sun) ? S.objects.light.find(o => o.type === 'Directional' && L(o.id).Light.Sun).id : 'L1';
  const sunL = L(sunId).Light;
  const sunDir = dirFrom(sunL.VerticalRotation, sunL.HorizontalRotation);
  U.u_sunDir = sunDir; U.u_sunCol = mul(lcol(sunId), 3.2);
  [U.u_sunSh, U.u_sunShStr, U.u_sunK] = shadowK(sunId);
  const other = sunId === 'L1' ? 'L2' : 'L1';
  const b = camBasis();
  U.u_camLDir = other === 'L2' ? mul(b.fw, -1) : dirFrom(L(other).Light.VerticalRotation, L(other).Light.HorizontalRotation);
  U.u_camLCol = mul(lcol(other), 2);
  U.u_ptPos = LIGHT_POS.L3; U.u_ptCol = mul(lcol('L3'), 4); U.u_ptRange = L('L3').Light.Range;
  [U.u_ptSh, U.u_ptShStr, U.u_ptK] = shadowK('L3');
  const spD = dirFrom(L('L4').Light.VerticalRotation, L('L4').Light.HorizontalRotation);
  U.u_spPos = LIGHT_POS.L4; U.u_spDir = mul(spD, -1); U.u_spCol = mul(lcol('L4'), 6); U.u_spRange = L('L4').Light.Range;
  U.u_spCos = Math.cos(L('L4').Light.SpotAngle * 0.5 * D2R);
  [U.u_spSh, U.u_spShStr, U.u_spK] = shadowK('L4');
  U.u_shadowDist = S.vals.ShadowQuality.Distance * (val('ShadowQuality', 'Shadows') === 'Off' ? 0 : 1);
  U.u_contact = on('ContactShadows') ? 1 : 0;

  // ---- sky and ambient
  const sky = val('Sky', 'Type'), sv = S.vals.Sky;
  const types = ['Game', 'Cubemap', 'Procedural', 'Gradient', 'Hemisphere', 'Four Colors', 'AIO Sky', 'Ground Projection'];
  U.u_skyType = types.indexOf(sky);
  U.u_skyExp = ['Cubemap', 'Procedural', 'Ground Projection'].includes(sky) ? sv.Exposure : 1;
  U.u_skyRot = (sky === 'Cubemap' || sky === 'Ground Projection' ? sv.Rotation : 0) * D2R;
  let A = [0.18, 0.36, 0.78], Bc = [0.72, 0.78, 0.86], Cc = [0.26, 0.24, 0.22], Dc = [0, 0, 0], E = [0.3, 0.28, 0.26];
  let p1 = 0, p2 = 0, p3 = 0, p4 = 0;
  if (sky === 'Cubemap' || sky === 'Ground Projection') {
    const pal = {
      'Studio Grey': [[0.42, 0.43, 0.45], [0.55, 0.56, 0.58], [0.3, 0.3, 0.31], 0],
      'Sunset Beach': [[0.16, 0.22, 0.48], [1.0, 0.5, 0.25], [0.3, 0.22, 0.18], 1],
      'Overcast Field': [[0.5, 0.53, 0.58], [0.72, 0.74, 0.76], [0.25, 0.28, 0.2], 0],
      'Night City': [[0.01, 0.015, 0.04], [0.12, 0.07, 0.16], [0.05, 0.04, 0.05], 0],
      'Clear Noon': [[0.1, 0.32, 0.85], [0.62, 0.8, 1.0], [0.32, 0.3, 0.26], 1],
    }[val('Sky', 'Cubemap')];
    const tint = mul(rgb(sv.Tint), 4.6);
    [A, Bc, Cc] = pal.slice(0, 3).map(c => sky === 'Cubemap' ? c.map((x, i) => x * tint[i]) : c);
    p1 = pal[3]; p2 = val('Sky', 'Cubemap') === 'Night City' ? 1 : 0;
    p3 = sky === 'Ground Projection' && sv.GroundProjection ? 1 : 0; p4 = sv.Horizon;
    if (sky === 'Ground Projection') { const tw = sv.Temperature / 100, tn = sv.GpTint / 100; const wb = [1 + tw * 0.3, 1 + tn * 0.2, 1 - tw * 0.3]; [A, Bc, Cc] = [A, Bc, Cc].map(c => c.map((x, i) => x * wb[i])); }
  } else if (sky === 'Procedural') {
    const tint = mul(rgb(sv.SkyTint), 4.6), th = sv.Thickness;
    A = [0.1, 0.28, 0.75].map((x, i) => x * tint[i] * (0.4 + th * 0.6)); Bc = [0.75, 0.78, 0.82].map((x, i) => x * (0.6 + 0.4 * th) * tint[i]);
    Cc = rgb(sv.GroundColor); p1 = sv.SunSize; p2 = ['None', 'Simple', 'High Quality'].indexOf(val('Sky', 'SunDisk'));
  } else if (sky === 'Gradient') { A = mul(rgb(sv.TopColor), sv.TopIntensity); Bc = mul(rgb(sv.BottomColor), sv.BottomIntensity); Cc = Bc; }
  else if (sky === 'Hemisphere') { A = rgb(sv.NorthPole); Bc = rgb(sv.Equator); Cc = rgb(sv.SouthPole); }
  else if (sky === 'Four Colors') { A = rgb(sv.Color1); Bc = rgb(sv.Color2); Cc = rgb(sv.Color4); Dc = rgb(sv.Color3); p1 = sv.Exponent1; }
  else if (sky === 'AIO Sky') {
    A = rgb(sv.DaySky); Bc = rgb(sv.DayAtmosphere); Cc = rgb(sv.SunsetSky); Dc = rgb(sv.NightSky); E = rgb(sv.AioGroundColor);
    p1 = sv.CloudDensity; p2 = sv.CloudScale; p3 = sv.CloudBrightness; p4 = sv.StarScale;
  }
  U.u_skyA = A; U.u_skyB = Bc; U.u_skyC = Cc; U.u_skyD = Dc; U.u_skyE = E;
  U.u_skyP1 = p1; U.u_skyP2 = p2; U.u_skyP3 = p3; U.u_skyP4 = p4;
  U.u_sunSize = sky === 'Procedural' ? sv.SunSize : 0.04;
  U.u_cloudSpeed = sky === 'AIO Sky' ? sv.TimeScale : 0;
  const amb = val('Ambient', 'Source'), av = S.vals.Ambient;
  U.u_ambMode = ['Sky', 'Gradient', 'Color'].indexOf(amb);
  U.u_ambInt = amb === 'Sky' ? av.Intensity : 1;
  U.u_ambSky = rgb(av.SkyColor); U.u_ambHor = rgb(av.HorizonColor); U.u_ambGnd = rgb(av.GroundColor); U.u_ambCol = rgb(av.Color);

  // ---- surfaces: occlusion, GI, reflections, skin, weather
  const ao = S.vals.AmbientOcclusion;
  U.u_ao = on('AmbientOcclusion') ? (val('AmbientOcclusion', 'Engine') === 'Standard' ? ao.Intensity : ao.AmpIntensity) : 0;
  U.u_aoRad = val('AmbientOcclusion', 'Engine') === 'Standard' ? (val('AmbientOcclusion', 'Mode') === 'Scalable' ? ao.Radius : ao.Thickness * 0.12) : ao.AmpRadius * 0.1;
  U.u_aoDirect = ao.DirectLighting;
  const gi = val('GI', 'Engine');
  U.u_gi = deferred ? (gi === 'SEGI' ? S.vals.GI.SegiGain : gi === 'Radiant' ? S.vals.GI.RadiantIntensity * 0.5 : 0) + (on('SSGI') ? S.vals.SSGI.DiffuseIntensity * 0.5 : 0) : 0;
  const probes = S.objects.probe.filter(p => p.on);
  U.u_probe = probes.length ? probes.reduce((s, p) => s + S.objVals[p.id].Probe.Intensity, 0) / probes.length : 0;
  const ssr = val('SSR', 'Engine');
  U.u_ssr = deferred && ssr !== 'Off' ? (ssr === 'Stochastic' ? S.vals.SSR.StoIntensity : ssr === 'Shiny' ? Math.min(1, S.vals.SSR.ShinyIntensity) : 1) : 0;
  U.u_planar = on('Planar') ? S.vals.Planar.Intensity : 0;
  U.u_ro = on('ReflectionOcclusion') ? S.vals.ReflectionOcclusion.Intensity : 0;
  const sss = val('SSS', 'Engine');
  U.u_sss = sss === 'HSSSS' ? (deferred ? S.vals.SSS.TranslucencyWeight : 0) : sss === 'Legacy' ? S.vals.SSS.SkinOpacity : 0;
  const snow = on('Snow') && deferred;
  U.u_snow = snow ? S.vals.Snow.Amount : 0; U.u_snowThr = S.vals.Snow.SlopeThreshold; U.u_snowSharp = S.vals.Snow.SlopeSharpness;
  U.u_snowTint = rgb(S.vals.Snow.Tint); U.u_snowGlitter = S.vals.Snow.Glitter; U.u_snowGround = snow ? S.vals.Snow.GroundCoverage : 0;
  const rain = on('Rain');
  U.u_wet = rain ? S.vals.Rain.Wetness * (S.vals.Rain.ScreenSpaceWetness && !deferred ? 0.35 : 1) : 0;
  U.u_ripple = rain && deferred && S.vals.Rain.ScreenSpaceWetness ? S.vals.Rain.RippleStrength : 0;
  U.u_rippleScale = S.vals.Rain.RippleScale; U.u_puddle = S.vals.Rain.PuddleFalloff;

  // ---- fog and volumes
  const gf = S.vals.GlobalFog;
  U.u_fog = on('GlobalFog') ? 1 : 0; U.u_fogMode = ['Linear', 'Exponential', 'Exp. Squared'].indexOf(val('GlobalFog', 'Mode'));
  U.u_fogCol = rgb(gf.Color); U.u_fogStart = gf.StartDistance; U.u_fogDist = gf.DistanceFog ? 1 : 0;
  U.u_fogH = gf.HeightFog ? gf.Height : 0; U.u_fogHD = gf.HeightDensity;
  const af = S.vals.AtmosphericFog;
  U.u_atm = on('AtmosphericFog') ? af.Density : 0; U.u_atmStart = af.MinDistance; U.u_atmAmb = rgb(af.AmbientColor);
  U.u_atmSun = af.SunStrength; U.u_atmSunCol = val('AtmosphericFog', 'SunMode') === 'Custom' ? rgb(af.SunColor) : rgb(sunL.Color);
  U.u_atmBase = af.MinHeight; U.u_atmFade = af.TransitionLength; U.u_atmNoise = af.Noise ? 1 : 0;
  const lv = S.objVals[sunId].LightVolume;
  U.u_volSun = on('Volumetrics') && lv.Enabled && lit(sunId) ? lv.Scattering * 0.25 : 0; U.u_volMie = lv.MieG;
  U.u_volPt = on('Volumetrics') && S.objVals.L3.LightVolume.Enabled && lit('L3') ? S.objVals.L3.LightVolume.Scattering * 0.3 : 0;
  U.u_aura = on('Aura') ? S.vals.Aura.Density * S.vals.Aura.Scattering * 0.5 : 0;
  U.u_auraCol = mul(rgb(S.vals.Aura.Color), 1 + S.vals.Aura.ColorStrength);
  const vl = S.objVals.L4.LightVL2;
  U.u_vl2 = on('VolumetricLights2') && vl.Enabled && lit('L4') ? vl.Density * vl.Brightness * 0.25 : 0;
  U.u_vl2Dust = on('VolumetricLights2') && vl.Enabled && vl.Dust ? vl.DustBrightness : 0;

  // ---- post
  U.u_bypass = S.bypass ? 1 : 0;
  const aa = val('AntiAliasing', 'Mode'), av2 = S.vals.AntiAliasing;
  U.u_aaMode = ['Off', 'FXAA', 'SMAA', 'TAA', 'CTAA', 'FSR3'].indexOf(aa);
  U.u_aaSharp = aa === 'TAA' ? av2.TaaSharpness * 0.25 : aa === 'CTAA' ? av2.CtaaSharpness * 0.5 : aa === 'FSR3' && av2.FsrSharpen ? av2.FsrSharpness * 0.6 : 0;
  const bl = S.vals.Bloom, std = val('Bloom', 'Engine') === 'Standard';
  U.u_bloom = on('Bloom') ? (std ? bl.Intensity : bl.BIntensity) * 0.08 : 0;
  U.u_bloomThr = std ? bl.Threshold : bl.BThreshold; U.u_bloomKnee = bl.SoftKnee;
  U.u_bloomCol = std ? rgb(bl.Color) : [1, 1, 1]; U.u_bloomAna = std ? bl.AnamorphicRatio : 0; U.u_bloomDiff = std ? bl.Diffusion : 6;
  U.u_dirt = on('Bloom') && val('Bloom', 'LensDirt') !== 'None' ? bl.DirtIntensity : 0;
  U.u_flare = on('Bloom') && !std ? bl.FlareIntensity * 0.15 : 0; U.u_flareCol = rgb(bl.FlareTint); U.u_flareVert = bl.FlareVertical ? 1 : 0;
  // Sun on screen, for flares and shafts.
  const sp = project(sunDir.map((d, i) => b.pos[i] + d * 500), b);
  U.u_sunScr = [sp[0], sp[1], sp[2] > 0 && lit(sunId) ? 1 : 0];
  U.u_sunFlare = on('SunFlares') ? S.vals.SunFlares.Intensity : 0; U.u_sunRays = S.vals.SunFlares.DiffractionIntensity; U.u_sunDisk = S.vals.SunFlares.DiskSize;
  const ae = S.vals.AutoExposure;
  U.u_ae = on('AutoExposure') ? 1 : 0; U.u_aeComp = ae.Compensation; U.u_aeMin = ae.MinEV; U.u_aeMax = ae.MaxEV;
  const cg = S.vals.ColorGrading, cgOn = on('ColorGrading');
  U.u_cg = cgOn ? 1 : 0;
  U.u_tonemap = cgOn ? ['None', 'Neutral', 'ACES', 'AgX', 'PBR'].indexOf(val('ColorGrading', 'Tonemapper')) : 2;
  U.u_agxLook = ['Base', 'Punchy', 'Golden'].indexOf(val('ColorGrading', 'AgxLook'));
  U.u_lut = ['None', 'Kodak 2383', 'Fuji 3510', 'Bleach Bypass', 'Teal Orange'].indexOf(val('ColorGrading', 'Lut')); U.u_lutBlend = cg.LutBlend;
  U.u_postExp = cg.PostExposure; U.u_contrast = cg.Contrast / 100; U.u_sat = cg.Saturation / 100; U.u_vib = cg.Vibrance / 100;
  U.u_hue = cg.HueShift * D2R; U.u_temp = cg.Temperature / 100; U.u_tint = cg.Tint / 100;
  U.u_lift = rgb(cg.Lift); U.u_gamma = rgb(cg.Gamma); U.u_gain = rgb(cg.Gain);
  U.u_okL = cg.OkLightness; U.u_okC = cg.OkChroma; U.u_okCon = cg.OkContrast; U.u_okH = cg.OkHue * D2R;
  U.u_mixR = [cg.RedR, cg.RedG, cg.RedB].map(x => x / 100); U.u_mixG = [cg.GreenR, cg.GreenG, cg.GreenB].map(x => x / 100); U.u_mixB = [cg.BlueR, cg.BlueG, cg.BlueB].map(x => x / 100);
  U.u_clip = cgOn && cg.ShowClipping ? 1 : 0; U.u_clipLo = cg.ShadowThreshold; U.u_clipHi = cg.HighlightThreshold;
  // Depth of field: the lens maths of PPv2, in pixels of this picture.
  const dof = S.vals.DepthOfField, H = canvasH();
  const focus = val('DepthOfField', 'Focus');
  const want = focus === 'Manual' ? dof.FocusDistance : focus === 'Target' ? Math.hypot(...HEAD.map((h, i) => h - b.pos[i])) : -1;
  if (want > 0) cam.focus += (want - cam.focus) * Math.min(1, (t.dt || 0.016) * dof.FocusSpeed * (focus === 'Manual' ? 100 : 1));
  const f = dof.FocalLength / 1000, Fd = Math.max(cam.focus, f + 0.01);
  U.u_dof = on('DepthOfField') ? 1 : 0; U.u_dofFocus = Fd; U.u_dofAuto = focus === 'Auto' && val('DepthOfField', 'Engine') === 'Advanced' ? 1 : 0;
  U.u_dofCoc = f * f / (dof.Aperture * (Fd - f)) / 0.024 * H;
  U.u_dofMax = ({ S: 7, M: 12, L: 18, XL: 26 })[val('DepthOfField', 'MaxBlur')] * H / 1080 * (val('DepthOfField', 'Engine') === 'Advanced' ? dof.Radius : 1);
  U.u_dofN = clamp(Math.round(dof.Samples / 16), 12, 64); U.u_dofPoint = [dof.FocusPoint[0], dof.FocusPoint[1], 0];
  U.u_dofShow = dof.ShowFocus ? 1 : 0; U.u_bokeh = val('DepthOfField', 'Engine') === 'Advanced' ? dof.BokehBoost - 1 : 0;
  const vg = S.vals.Vignette;
  U.u_vig = on('Vignette') ? vg.Intensity : 0; U.u_vigSm = vg.Smoothness; U.u_vigRound = vg.Roundness; U.u_vigCol = rgb(vg.Color);
  U.u_vigRounded = vg.Rounded ? 1 : 0; U.u_vigCtr = [vg.Center[0], vg.Center[1], 0];
  U.u_ca = on('ChromaticAberration') ? S.vals.ChromaticAberration.Intensity : 0;
  U.u_dist = on('LensDistortion') ? S.vals.LensDistortion.Distortion : 0; U.u_disp = on('LensDistortion') ? S.vals.LensDistortion.Dispersion : 0;
  const gr = S.vals.Grain;
  U.u_grain = on('Grain') ? gr.Intensity : 0; U.u_grainSize = gr.Size; U.u_grainLum = gr.Luminance; U.u_grainCol = gr.Colored ? 1 : 0;
  const sh = S.vals.Sharpen, shm = val('Sharpen', 'Method');
  U.u_sharp = on('Sharpen') ? (shm === 'Edge' ? sh.Strength * 0.4 : sh.Sharpness * 1.2) : 0; U.u_sharpThr = shm === 'Edge' ? sh.Threshold : 0;
  U.u_mb = on('MotionBlur') ? S.vals.MotionBlur.ShutterAngle / 360 : 0; U.u_mbVel = [cam.vel[0], cam.vel[1], 0];
  const ss = S.vals.SunShafts;
  U.u_shafts = on('SunShafts') ? ss.Intensity : 0; U.u_shaftsCol = rgb(ss.Color); U.u_shaftsThr = rgb(ss.Threshold)[0];
  U.u_shaftsLen = ss.Range; U.u_shaftsRad = ss.MaxRadius;
  U.u_shaftsPos = val('SunShafts', 'Source') === 'Sun Light' ? U.u_sunScr : [ss.Position[0], ss.Position[1], 1];
  const ts = S.vals.TiltShift;
  U.u_tilt = on('TiltShift') ? ts.Radius : 0; U.u_tiltOff = ts.Offset; U.u_tiltArea = ts.Area; U.u_tiltSpread = ts.Spread; U.u_tiltPrev = ts.Preview ? 1 : 0;
  const px = S.vals.Pixelize;
  U.u_pix = on('Pixelize') ? px.PixelSize : 0; U.u_pixShape = BYID.Pixelize.params[0].names.indexOf(val('Pixelize', 'Shape'));
  U.u_pixRatio = px.AutoRatio ? 1 : px.PixelRatio; U.u_pixLed = px.LedRadius; U.u_pixBg = rgb(px.Background);
  const crt = S.vals.CRT;
  U.u_crt = on('CRT') ? 1 : 0; U.u_crtBleed = crt.Bleeding; U.u_crtFringe = crt.Fringing; U.u_crtScan = crt.Scanline;
  const ed = S.vals.EdgeDetection;
  U.u_edge = on('EdgeDetection') ? 1 : 0; U.u_edgeAlg = ['Roberts', 'Sobel', 'Scharr', 'Neon'].indexOf(val('EdgeDetection', 'Algorithm'));
  U.u_edgeW = ed.EdgeWidth; U.u_edgeCol = rgb(ed.EdgeColor); U.u_edgeBg = rgb(ed.Background); U.u_edgeFade = ed.BackgroundFade; U.u_edgeBright = ed.Brightness;
  const as = S.vals.Ascii;
  U.u_ascii = on('Ascii') ? 1 : 0; U.u_asciiTint = rgb(as.Tint); U.u_asciiBlend = as.BlendRatio; U.u_asciiScale = as.Scale;
  const lk = S.vals.LightLeaks;
  U.u_leak = on('LightLeaks') ? lk.Intensity : 0; U.u_leakSpeed = lk.MoveSpeed; U.u_leakRYB = [lk.Red, lk.Yellow, lk.Blue];
  const rs = S.vals.RGBSplit, style = +val('RGBSplit', 'Style');
  U.u_rgb = on('RGBSplit') ? (style === 3 ? rs.S3Amount / 40 : style === 4 ? rs.S4Intensity : rs.Amount) * 0.01 : 0;
  U.u_rgbDir = ['Horizontal', 'Vertical', 'Both'].indexOf(val('RGBSplit', 'Direction')); U.u_rgbSpeed = style === 4 ? rs.S4Speed * 10 : rs.Speed; U.u_rgbStyle = style;
  const ib = S.vals.ImageBlock;
  U.u_block = on('ImageBlock') ? Math.max(0.2, ib.Amount * 0.3) : 0; U.u_blockSize = Math.max(2, ib.BlockSize || 8); U.u_blockSpeed = ib.Speed; U.u_blockRGB = ib.RGBSplitIntensity;
  const an = S.vals.AnalogNoise;
  U.u_analog = on('AnalogNoise') ? 1 : 0; U.u_analogSpeed = an.Speed; U.u_analogFade = an.Fading; U.u_analogJit = an.JitterThreshold;
  const sj = S.vals.ScanLineJitter;
  U.u_scan = on('ScanLineJitter') ? sj.Intensity : 0; U.u_scanDir = val('ScanLineJitter', 'Direction') === 'Vertical' ? 1 : 0; U.u_scanFreq = sj.Frequency;
  const rv = S.vals.Rain;
  U.u_rain = rain ? rv.Intensity * Math.min(1, rv.Particles / 20000) : 0; U.u_rainLen = rv.LengthScale / 50; U.u_rainSize = rv.DropSize;
  U.u_rainWind = [rv.Velocity[0] / 60, rv.Velocity[2] / 60, rv.PlaybackSpeed];
  U.u_snowfall = on('Snow') && S.vals.Snow.Snowfall ? S.vals.Snow.SnowfallIntensity : 0; U.u_snowSpeed = S.vals.Snow.SnowfallSpeed; U.u_snowWind = S.vals.Snow.SnowfallWind;
  const fr = S.vals.Frost, sfr = on('Snow') && S.vals.Snow.CameraFrost;
  U.u_frost = on('Frost') ? fr.Level : sfr ? S.vals.Snow.FrostIntensity * 0.5 : 0;
  U.u_frostOp = on('Frost') ? fr.Opacity : 0.8; U.u_frostDist = on('Frost') ? fr.Distortion : S.vals.Snow.FrostDistortion;
  U.u_frostTint = on('Frost') ? [1, 1, 1] : rgb(S.vals.Snow.FrostTint);
  const ld = S.vals.LensDrops;
  U.u_drops = on('LensDrops') ? Math.min(1, ld.SpawnRate / 300) : 0; U.u_dropsBlur = ld.Blur ? ld.BlurSize : 0; U.u_dropsFog = rgb(ld.FogColor);
  U.u_under = on('Underwater') ? 1 : 0;
  return U;
}
function canvasH() { return R.h || 720; }
function project(p, b) {
  const d = p.map((x, i) => x - b.pos[i]);
  const z = d[0] * b.fw[0] + d[1] * b.fw[1] + d[2] * b.fw[2];
  const x = d[0] * b.right[0] + d[1] * b.right[1] + d[2] * b.right[2];
  const y = d[0] * b.up[0] + d[1] * b.up[1] + d[2] * b.up[2];
  const tanf = Math.tan(R.fov * 0.5), asp = R.w / R.h;
  return [0.5 + x / (z * tanf * asp) * 0.5, 0.5 + y / (z * tanf) * 0.5, z];
}

// ------------------------------------------------------------------ shaders
const COMMON = `
float hash(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float hash3(vec3 p){return hash(p.xy+p.z*17.13);}
float vnoise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
float fbm(vec2 p){float s=0.,a=.5;for(int i=0;i<5;i++){s+=a*vnoise(p);p*=2.03;a*=.5;}return s;}
float lum(vec3 c){return dot(c,vec3(.2126,.7152,.0722));}
bool is(float v,float k){return abs(v-k)<.5;}
`;

const SCENE_FS = `
uniform vec2 u_res; uniform float u_time; uniform vec3 u_camPos,u_fw,u_rt,u_up; uniform float u_tanf; uniform vec2 u_jit;
out vec4 o;
float sdBox(vec3 p,vec3 b){vec3 q=abs(p)-b;return length(max(q,0.))+min(max(q.x,max(q.y,q.z)),0.);}
float sdCap(vec3 p,vec3 a,vec3 b,float r){vec3 pa=p-a,ba=b-a;float h=clamp(dot(pa,ba)/dot(ba,ba),0.,1.);return length(pa-ba*h)-r;}
const vec3 LANTERN=vec3(-1.5,.9,.8);
vec2 map(vec3 p){
  vec2 r=vec2(p.y,1.);
  float d=sdBox(p-vec3(0.,2.2,-4.2),vec3(7.,2.2,.15)); if(d<r.x) r=vec2(d,2.);
  d=sdBox(p-vec3(-3.,2.2,-2.4),vec3(.16,2.2,.16)); if(d<r.x) r=vec2(d,3.);
  d=sdBox(p-vec3(3.4,.35,-2.8),vec3(.45,.35,.45)); if(d<r.x) r=vec2(d,3.);
  d=sdCap(p,vec3(0.,.06,0.),vec3(0.,1.18,0.),.2); d=min(d,sdCap(p,vec3(-.2,1.3,0.),vec3(-.9,1.33,0.),.055)); d=min(d,sdCap(p,vec3(.2,1.3,0.),vec3(.9,1.33,0.),.055));
  d=min(d,sdCap(p,vec3(-.16,1.22,0.),vec3(.16,1.22,0.),.1)); if(d<r.x) r=vec2(d,4.);
  d=min(length(p-vec3(0.,1.56,0.))-.145,sdCap(p,vec3(0.,1.25,0.),vec3(0.,1.45,0.),.055)); d=min(d,min(length(p-vec3(-.97,1.33,0.))-.05,length(p-vec3(.97,1.33,0.))-.05)); if(d<r.x) r=vec2(d,5.);
  d=max(length(p-vec3(0.,1.61,-.025))-.168,-sdBox(p-vec3(0.,1.5,.12),vec3(.13,.1,.12))); d=max(d,1.36-p.y); if(d<r.x) r=vec2(d,6.);
  d=min(min(length(p-vec3(1.25,1.45,-.9)),length(p-vec3(1.85,1.45,-1.3))),length(p-vec3(2.45,1.45,-1.7)))-.18; if(d<r.x) r=vec2(d,7.);
  d=length(p-LANTERN)-.07; if(d<r.x) r=vec2(d,8.);
  return r;
}
vec3 nrm(vec3 p){vec2 e=vec2(.0015,-.0015);return normalize(e.xyy*map(p+e.xyy).x+e.yyx*map(p+e.yyx).x+e.yxy*map(p+e.yxy).x+e.xxx*map(p+e.xxx).x);}
vec2 march(vec3 ro,vec3 rd,float tmax,int steps){float t=.01;for(int i=0;i<140;i++){if(i>=steps)break;vec2 h=map(ro+rd*t);if(h.x<.0008*t){return vec2(t,h.y);}t+=h.x;if(t>tmax)break;}return vec2(-1.,0.);}
float shadow(vec3 ro,vec3 rd,float tmax,float k){float res=1.,t=.02;for(int i=0;i<40;i++){float h=map(ro+rd*t).x;res=min(res,k*h/t);t+=clamp(h,.02,.4);if(res<.002||t>tmax)break;}return clamp(res,0.,1.);}
float occl(vec3 p,vec3 n,float rad){float o=0.,s=1.;for(int i=1;i<=5;i++){float h=rad*float(i)/5.;o+=(h-map(p+n*h).x)*s;s*=.7;}return clamp(1.-o*2.2/rad*.35,0.,1.);}
vec3 sunDir(){return normalize(u_sunDir);}
vec3 sky(vec3 rd){
  float c=cos(u_skyRot),s=sin(u_skyRot); rd.xz=mat2(c,-s,s,c)*rd.xz;
  vec3 sd=sunDir(); sd.xz=mat2(c,-s,s,c)*sd.xz;
  float y=rd.y; vec3 col; float sunAmt=0.;
  if(is(u_skyType,3.)){col=mix(u_skyB,u_skyA,smoothstep(-.3,.6,y));}
  else if(is(u_skyType,4.)){col=y>0.?mix(u_skyB,u_skyA,pow(y,.6)):mix(u_skyB,u_skyC,pow(-y,.6));}
  else if(is(u_skyType,5.)){float e=max(u_skyP1,1.);col=u_skyA*pow(max(y,0.),e*.15)+u_skyB*pow(max(rd.x,0.),e*.2)+u_skyD*pow(max(-rd.z,0.),e*.2)+u_skyC*pow(max(-y,0.),e*.15);}
  else if(is(u_skyType,6.)){
    float h=sd.y; float day=smoothstep(-.05,.25,h), dusk=1.-abs(h-.05)*5.;
    vec3 top=mix(u_skyD,u_skyA,day), hor=mix(u_skyD*1.5,u_skyB,day); hor=mix(hor,u_skyC,clamp(dusk,0.,1.)*.8);
    col=y>0.?mix(hor,top,pow(y,.5)):mix(hor,u_skyE,smoothstep(0.,-.1,y));
    if(y>0.){vec2 uv=rd.xz/(y+.15)*u_skyP2*.6+u_time*u_cloudSpeed*vec2(4.,1.);float cl=smoothstep(.45-u_skyP1*.35,.9,fbm(uv));col=mix(col,mix(vec3(.15),vec3(1.,.97,.92)*(1.+u_skyP3),day)*mix(.4,1.,max(dot(rd,sd),0.)),cl*.85);
      col+=(1.-day)*step(.996-u_skyP4*.004,hash(floor(rd.xz/(y+.1)*300.)))*1.5;}
    sunAmt=day;
  }
  else{
    col=y>0.?mix(u_skyB,u_skyA,pow(y,.45)):mix(u_skyB,u_skyC,smoothstep(0.,-.15,y));
    if(is(u_skyType,2.)&&u_skyP2<.5) sunAmt=0.; else sunAmt=is(u_skyType,1.)||is(u_skyType,7.)?u_skyP1:1.;
    if(u_skyP2>.5&&is(u_skyType,1.)&&y>0.) col+=step(.997,hash(floor(rd.xz/(y+.1)*400.)))*.8;
    if(is(u_skyType,7.)&&u_skyP3>.5&&y<u_skyP4*.1) col=u_skyC*(.7+.3*vnoise(rd.xz/max(-y,.02)*4.));
  }
  float sz=max(u_sunSize,.005);
  col+=sunAmt*u_sunCol*.35*(smoothstep(1.-sz*.08,1.-sz*.06,dot(rd,sd))*30.+pow(max(dot(rd,sd),0.),64.)*.6);
  return col*u_skyExp;
}
vec3 ambient(vec3 n){
  if(is(u_ambMode,1.)) return n.y>0.?mix(u_ambHor,u_ambSky,n.y):mix(u_ambHor,u_ambGnd,-n.y);
  if(is(u_ambMode,2.)) return u_ambCol;
  vec3 up=sky(normalize(vec3(n.x*.5,max(n.y,0.)+.35,n.z*.5))), dn=u_skyC*.6;
  return mix(dn,up,n.y*.5+.5)*u_ambInt*.9;
}
struct Mat{vec3 alb;float rough;vec3 emi;float skin;float spec;};
Mat material(float id,vec3 p,vec3 n){
  Mat m; m.emi=vec3(0.); m.skin=0.; m.spec=.04; m.rough=.6;
  if(id<1.5){float pl=floor(p.x*2.2); float g=fbm(vec2(p.x*2.2,p.z*.6+pl*7.)*vec2(1.,6.)); m.alb=vec3(.23,.15,.09)*(.65+.6*g)*(.85+.3*hash(vec2(pl,1.))); m.alb*=1.-.6*smoothstep(.02,0.,abs(fract(p.x*2.2)-.5)-.47); m.rough=.45;}
  else if(id<2.5){m.alb=vec3(.16,.15,.14)*(.8+.4*fbm(p.xy*3.)); m.rough=.8;
    vec2 q=p.xy; bool w1=q.x>1.1&&q.x<4.3&&q.y>.7&&q.y<3.5, w2=q.x<-1.4&&q.x>-4.6&&q.y>.7&&q.y<3.5;
    if((w1||w2)&&n.z>.5){vec2 g=fract(vec2(q.x*2.6,q.y*2.4)); float frame=step(.1,g.x)*step(.1,g.y)*step(g.x,.97)*step(g.y,.97); m.alb=mix(vec3(.08,.05,.03),vec3(.9,.86,.78),frame); m.emi=frame*(w1?vec3(1.,.82,.6)*1.4:vec3(.9,.8,.7)*.45)*(.85+.15*vnoise(q*5.));}}
  else if(id<3.5){m.alb=vec3(.07,.045,.03)*(.8+.4*fbm(p.yz*vec2(8.,1.))); m.rough=.55;}
  else if(id<4.5){float k=vnoise(p.xy*180.)*.5+vnoise(p.yz*90.)*.5; m.alb=vec3(.2,.21,.23)*(.75+.5*k); m.rough=.9;
    if(p.y<1.05&&abs(p.x)<.21&&p.z>0.){m.alb=vec3(.03)+vec3(.55)*step(.9,vnoise(p.xy*60.)); m.rough=.6;}}
  else if(id<5.5){m.alb=vec3(.82,.58,.5); m.rough=.45; m.skin=1.;
    if(p.z>.1&&abs(p.y-1.57)<.016&&abs(abs(p.x)-.05)<.02) m.alb=vec3(.06,.04,.04);}
  else if(id<6.5){float s=vnoise(vec2(atan(p.x,p.z)*40.,p.y*6.)); m.alb=vec3(.48,.24,.32)*(.6+.6*s); m.rough=.35; m.spec=.06;}
  else if(id<7.5){m.alb=vec3(.88); m.rough=.25;}
  else {m.alb=vec3(0.); m.emi=normalize(u_ptCol+1e-4)*6.*step(.001,lum(u_ptCol));}
  return m;
}
vec3 light1(Mat m,vec3 n,vec3 v,vec3 l,vec3 col,float sh){
  float nl=dot(n,l); float k=m.skin*u_sss;
  float diff=mix(max(nl,0.),max((nl+.5)/1.5,0.),k)*sh;
  vec3 hv=normalize(l+v); float g=1.-m.rough; float spec=pow(max(dot(n,hv),0.),2.+g*g*200.)*(1.+g*20.)*m.spec*max(nl,0.)*sh;
  vec3 sss=k*vec3(.9,.25,.15)*max(0.,.45-abs(nl))*.6*mix(.5,1.,sh);
  return col*(m.alb*diff+spec+sss);
}
float shadowFast(vec3 ro,vec3 rd,float tmax){float t=.05;for(int i=0;i<16;i++){float h=map(ro+rd*t).x;if(h<.002)return 0.;t+=max(h,.1);if(t>tmax)break;}return 1.;}
// What a reflected ray sees: lit by the sun and the ambient, no shadows or further reflections.
vec3 shadeLite(vec3 p,vec3 n,float id){Mat m=material(id,p,n); vec3 sd=sunDir(); return m.emi+m.alb*(u_sunCol*max(dot(n,sd),0.)*shadowFast(p+n*.01,sd,10.)+ambient(n)*.55);}
vec3 shade(vec3 p,vec3 n,vec3 rd,float id,float t){
  const bool cheap=false;
  Mat m=material(id,p,n); vec3 v=-rd;
  // weather on the surfaces
  float up=n.y;
  if(u_snow>0.&&id<7.5&&id!=8.){float cov=smoothstep(u_snowThr-.25*(1.-u_snowSharp),u_snowThr+.05,up)*clamp(u_snow,0.,1.)*(.75+.25*vnoise(p.xz*4.));
    cov=max(cov,id<1.5?u_snowGround*2.*u_snow:0.); m.alb=mix(m.alb,u_snowTint*.92,cov); m.rough=mix(m.rough,.35,cov); m.skin*=1.-cov;
    m.emi+=cov*u_snowGlitter*step(.985,hash(floor(p.xz*90.)+floor(u_time*3.)))*vec3(2.);}
  float wet=0.;
  if(u_wet>0.&&id!=8.){wet=u_wet*mix(1.,smoothstep(-.2,.9,up),clamp(u_puddle/2.,0.,1.)); if(id==5.||id==6.) wet*=.3;
    m.alb*=1.-.45*wet; m.rough=mix(m.rough,.06,wet);
    if(u_ripple!=0.&&id<1.5){vec2 q=p.xz*u_rippleScale*.5; vec2 c=floor(q); float ph=fract(u_time*.8+hash(c)); float d=length(fract(q)-.5-(vec2(hash(c+3.),hash(c+7.))-.5)*.4);
      float ring=sin((d-ph*.5)*60.)*smoothstep(.5*ph,.5*ph-.08,d)*(1.-ph); n=normalize(n+vec3(ring*.15*u_ripple,0.,ring*.1*u_ripple));}}
  vec3 col=m.emi;
  // direct light
  float sdist=t<u_shadowDist?1.:0.;
  vec3 sd=sunDir();
  if(lum(u_sunCol)>0.){float sh=1.; if(u_sunSh>.5&&!cheap&&sdist>0.){sh=shadow(p+n*.004,sd,14.,u_sunK); sh=mix(1.,sh,u_sunShStr);} if(u_contact>.5&&!cheap) sh*=mix(1.,shadow(p+n*.004,sd,.35,40.),.6); col+=light1(m,n,v,sd,u_sunCol,sh);}
  if(lum(u_camLCol)>0.) col+=light1(m,n,v,normalize(u_camLDir),u_camLCol,1.);
  if(lum(u_ptCol)>0.&&id!=8.){vec3 L=u_ptPos-p; float d=length(L); L/=d; float att=pow(clamp(1.-d/u_ptRange,0.,1.),2.)/(1.+d*d*.5); float sh=1.;
    if(u_ptSh>.5&&!cheap&&att>.001){sh=mix(1.,shadow(p+n*.004,L,d-.1,u_ptK),u_ptShStr);} col+=light1(m,n,v,L,u_ptCol*att,sh);}
  if(lum(u_spCol)>0.){vec3 L=u_spPos-p; float d=length(L); L/=d; float cone=smoothstep(u_spCos,u_spCos+.04,dot(-L,normalize(u_spDir))); float att=cone*pow(clamp(1.-d/u_spRange,0.,1.),2.)/(1.+d*d*.15); float sh=1.;
    if(u_spSh>.5&&!cheap&&att>.001){sh=mix(1.,shadow(p+n*.004,L,d-.1,u_spK),u_spShStr);} col+=light1(m,n,v,L,u_spCol*att,sh);}
  // indirect light
  float ao=cheap?1.:occl(p,n,max(u_aoRad,.05));
  float aoAmt=mix(1.,ao,clamp(u_ao,0.,1.)*.9+.1)*mix(1.,ao,clamp(u_ao-1.,0.,3.)*.3);
  vec3 amb=ambient(n)*.55;
  vec3 bounce=u_gi*.22*u_sunCol*max(sd.y,0.)*vec3(.6,.42,.3)*(1.-max(n.y,0.)*.6);
  col+=m.alb*(amb+bounce)*aoAmt;
  col*=mix(1.,aoAmt,u_aoDirect*.5);
  // reflections: probes see the sky; SSR and planar see the scene
  float fres=pow(1.-max(dot(n,v),0.),5.)*.9+.04;
  float gloss=1.-m.rough;
  float refl=fres*gloss*gloss;
  if(!cheap&&refl>.01&&id!=8.){vec3 rr=reflect(rd,n); vec3 envc=sky(rr)*u_probe*mix(1.,ao,u_ro*.9);
    float sceneAmt=max(u_ssr*(id<1.5||id>6.5?1.:.6),id<1.5?u_planar:0.);
    if(sceneAmt>0.){vec2 h=march(p+n*.01,rr,25.,48); if(h.x>0.){vec3 hp=p+n*.01+rr*h.x; vec3 hn=nrm(hp); vec3 hc=shadeLite(hp,hn,h.y); envc=mix(envc,hc,min(sceneAmt,1.)*(u_ssr>0.&&u_planar<=0.?smoothstep(25.,10.,h.x):1.));}}
    col+=envc*refl*(1.+wet*1.5);}
  return col;
}
vec3 fog(vec3 col,vec3 ro,vec3 rd,float t){
  vec3 sd=sunDir(); float sunAmt=pow(max(dot(rd,sd),0.),8.);
  if(u_fog>.5){float d=max(t-u_fogStart,0.); float f=u_fogDist>.5?(is(u_fogMode,0.)?clamp(d/80.,0.,1.):is(u_fogMode,1.)?1.-exp(-d*.02):1.-exp(-pow(d*.025,2.))):0.;
    if(u_fogH>0.){float h=(ro.y+rd.y*min(t,200.)*.5); f=max(f,(1.-exp(-d*.02*u_fogHD))*clamp(1.-h/u_fogH,0.,1.));} col=mix(col,u_fogCol*(1.+sunAmt*.5)*(.4+.6*lum(u_ambSky+.3)),clamp(f,0.,1.));}
  if(u_atm>0.){float d=max(t-u_atmStart,0.); float h=ro.y+rd.y*min(t,100.)*.5; float hf=clamp(1.-(h-u_atmBase)/max(u_atmFade*.05,.1),0.,1.);
    float n=u_atmNoise>.5?.6+.8*fbm((ro.xz+rd.xz*min(t,40.))*.2+u_time*.05):1.;
    float f=(1.-exp(-d*u_atm*.12*n))*mix(.4,1.,hf); col=mix(col,u_atmAmb*.8+u_atmSunCol*u_atmSun*sunAmt*1.2,clamp(f,0.,1.));}
  return col;
}
vec3 volumes(vec3 ro,vec3 rd,float t){
  if(u_volSun+u_aura+u_vl2+u_volPt<=0.) return vec3(0.);
  float tm=min(t,18.); vec3 acc=vec3(0.); float st=tm/14.; vec3 sd=sunDir();
  float g=u_volMie; float ph=(1.-g*g)/pow(1.+g*g-2.*g*dot(rd,sd),1.5)*.08;
  float j=hash(gl_FragCoord.xy+fract(u_time)*13.);
  for(int i=0;i<14;i++){vec3 p=ro+rd*(float(i)+j)*st;
    float s=(u_volSun>0.||u_aura>0.)?shadowFast(p,sd,10.):0.;
    acc+=u_sunCol*s*(u_volSun*ph+u_aura*.02*u_auraCol);
    if(u_aura>0.) acc+=u_auraCol*u_aura*.004*lum(ambient(vec3(0,1,0)));
    if(u_vl2>0.){vec3 L=u_spPos-p; float d=length(L); float cone=smoothstep(u_spCos,u_spCos+.06,dot(-L/d,normalize(u_spDir))); acc+=u_spCol*cone*u_vl2*.02/(1.+d*d*.1)*(.7+.6*vnoise(p.xy*3.+u_time*.2));
      if(u_vl2Dust>0.) acc+=u_spCol*cone*u_vl2Dust*step(.995,hash(floor(p.xy*60.+u_time*.5)))*.1;}
    if(u_volPt>0.){float d=length(u_ptPos-p); acc+=u_ptCol*u_volPt*.01/(1.+d*d*3.);}
  }
  return acc*st;
}
void main(){
  vec2 uv=(gl_FragCoord.xy+u_jit)/u_res*2.-1.;
  vec3 rd=normalize(u_fw+uv.x*u_tanf*(u_res.x/u_res.y)*u_rt+uv.y*u_tanf*u_up);
  vec3 ro=u_camPos;
  vec2 h=march(ro,rd,${GL_FAR}.,140);
  vec3 col; float t;
  if(h.x<0.){col=sky(rd); t=${GL_FAR}.;}
  else{t=h.x; vec3 p=ro+rd*t; vec3 n=nrm(p); col=shade(p,n,rd,h.y,t);}
  col=fog(col,ro,rd,t)+volumes(ro,rd,t);
  o=vec4(max(col,0.),t);
}`;

const RESOLVE_FS = `
uniform sampler2D t_cur,t_hist; uniform vec2 u_res,u_cres; uniform float u_blend,u_edgeAA;
out vec4 o;
void main(){
  vec2 uv=gl_FragCoord.xy/u_res; vec2 cx=1./u_cres;
  vec4 c=texture(t_cur,uv);
  vec3 n0=texture(t_cur,uv+vec2(cx.x,0.)).rgb,n1=texture(t_cur,uv-vec2(cx.x,0.)).rgb,n2=texture(t_cur,uv+vec2(0.,cx.y)).rgb,n3=texture(t_cur,uv-vec2(0.,cx.y)).rgb;
  if(u_edgeAA>0.){float l=lum(c.rgb/(1.+c.rgb)); float e=max(max(abs(lum(n0/(1.+n0))-l),abs(lum(n1/(1.+n1))-l)),max(abs(lum(n2/(1.+n2))-l),abs(lum(n3/(1.+n3))-l)));
    c.rgb=mix(c.rgb,(n0+n1+n2+n3+c.rgb*2.)/6.,smoothstep(.04,.2,e)*u_edgeAA);}
  if(u_blend<1.){vec3 mn=min(min(n0,n1),min(n2,min(n3,c.rgb))),mx=max(max(n0,n1),max(n2,max(n3,c.rgb)));
    vec3 h=clamp(texture(t_hist,uv).rgb,mn,mx); c.rgb=mix(h,c.rgb,u_blend);}
  o=c;
}`;

const BRIGHT_FS = `
uniform sampler2D t_src; uniform vec2 u_res; uniform float u_thr,u_knee; out vec4 o;
void main(){vec2 uv=gl_FragCoord.xy/u_res; vec2 tx=.5/u_res;
  vec3 c=(texture(t_src,uv+tx).rgb+texture(t_src,uv-tx).rgb+texture(t_src,uv+vec2(tx.x,-tx.y)).rgb+texture(t_src,uv+vec2(-tx.x,tx.y)).rgb)*.25;
  float br=max(c.r,max(c.g,c.b)); float kn=u_thr*u_knee+1e-4; float soft=clamp(br-u_thr+kn,0.,2.*kn); soft=soft*soft/(4.*kn);
  float w=max(soft,br-u_thr)/max(br,1e-4); o=vec4(min(c*w,vec3(60.)),1.);}`;

const BLUR_FS = `
uniform sampler2D t_src; uniform vec2 u_res,u_dir; out vec4 o;
void main(){vec2 uv=gl_FragCoord.xy/u_res; vec3 s=texture(t_src,uv).rgb*.227;
  vec2 d=u_dir/u_res; s+=(texture(t_src,uv+d*1.38).rgb+texture(t_src,uv-d*1.38).rgb)*.316+(texture(t_src,uv+d*3.23).rgb+texture(t_src,uv-d*3.23).rgb)*.07;
  o=vec4(s,1.);}`;

const ADAPT_FS = `
uniform sampler2D t_src,t_prev; uniform float u_dt,u_up,u_down; out vec4 o;
void main(){float s=0.; for(int y=0;y<8;y++)for(int x=0;x<8;x++){vec2 uv=(vec2(x,y)+.5)/8.*.8+.1; s+=log2(max(lum(texture(t_src,uv).rgb),1e-4));}
  float cur=s/64.; float prev=texture(t_prev,vec2(.5)).r; float sp=cur>prev?u_up:u_down;
  o=vec4(sp<=0.?cur:mix(prev,cur,1.-exp(-u_dt*sp)),0.,0.,1.);}`;

const POST_FS = `
uniform sampler2D t_col,t_b1,t_b2,t_ae; uniform vec2 u_res; uniform float u_time; out vec4 o;
vec4 S0(vec2 uv){return texture(t_col,uv);}
float gF;
float cocAt(float d){return clamp(u_dofCoc*abs(d-gF)/max(d,1e-3),0.,u_dofMax);}
vec3 gather(vec2 uv,float maxr,float c0,bool tilt){
  vec4 cc=S0(uv); vec3 acc=cc.rgb; float w=1.;
  int n=int(u_dofN);
  for(int i=0;i<64;i++){ if(i>=n) break;
    float r=sqrt((float(i)+.5)/float(n))*maxr; float a=float(i)*2.39996;
    vec4 s=S0(uv+vec2(cos(a),sin(a))*r/u_res);
    float cs=tilt?c0:cocAt(s.a); float c=s.a<cc.a?cs:min(cs,c0);
    float wt=clamp(c-r+1.,0.,1.)*(1.+u_bokeh*max(lum(s.rgb)-1.,0.));
    acc+=s.rgb*wt; w+=wt; }
  return acc/w;
}
vec3 hdr(vec2 uv){
  vec3 c;
  if(u_dof>0.&&u_bypass<.5) c=gather(uv,u_dofMax,cocAt(S0(uv).a),false);
  else c=S0(uv).rgb;
  if(u_tilt>0.&&u_bypass<.5){float y=(uv.y-.5-u_tiltOff*.5)*2.; float b=clamp((abs(y)-u_tiltArea*.04)*u_tiltSpread*.4,0.,1.)*u_tilt*14.; if(b>.5) c=gather(uv,b,b,true);}
  if(u_mb>0.&&u_bypass<.5&&length(u_mbVel.xy)>1e-5){vec3 a=c; for(int i=1;i<10;i++) a+=S0(uv-u_mbVel.xy*u_mb*(float(i)/9.-.5)).rgb; c=a/10.;}
  return c;
}
vec3 aces(vec3 x){x*=.6;return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.,1.);}
vec3 neutral(vec3 x){x=max(x,0.);return x/(1.+x)*1.15;}
vec3 agx(vec3 v,float look){ mat3 m=mat3(.842479,.0423282,.0423756,.0784336,.878468,.0784336,.0792237,.0791661,.879142); v=m*max(v,1e-6); v=clamp((log2(v)+12.47393)/16.5,0.,1.);
  vec3 v2=v*v,v4=v2*v2; v=15.5*v4*v2-40.14*v4*v+31.96*v4-6.868*v2*v+.4298*v2+.1191*v-.00232;
  if(is(look,1.)){float l=lum(v); v=l+(v-l)*1.35; v=pow(max(v,0.),vec3(1.1));} if(is(look,2.)){v=pow(max(v*vec3(1.,.9,.5),0.),vec3(.8)); float l=lum(v); v=l+(v-l)*.8;}
  mat3 mi=mat3(1.19688,-.0528968,-.0529716,-.0980209,1.15190,-.0980435,-.0990297,-.0989612,1.15107); return pow(max(mi*v,0.),vec3(2.2)); }
vec3 pbrNeutral(vec3 c){float x=min(c.r,min(c.g,c.b)); float off=x<.08?x-6.25*x*x:.04; c-=off; float p=max(c.r,max(c.g,c.b)); if(p<.76) return c; float d=.24; float np=1.-d*d/(p+d-.76); c*=np/p; float g=1.-1./(.15*(p-np)+1.); return mix(c,vec3(np),g);}
vec3 toOk(vec3 c){vec3 l=vec3(.4122214708*c.r+.5363325363*c.g+.0514459929*c.b,.2119034982*c.r+.6806995451*c.g+.1073969566*c.b,.0883024619*c.r+.2817188376*c.g+.6299787005*c.b); l=sign(l)*pow(abs(l),vec3(1./3.)); return vec3(.2104542553*l.x+.7936177850*l.y-.0040720468*l.z,1.9779984951*l.x-2.4285922050*l.y+.4505937099*l.z,.0259040371*l.x+.7827717662*l.y-.8086757660*l.z);}
vec3 fromOk(vec3 c){vec3 l=vec3(c.x+.3963377774*c.y+.2158037573*c.z,c.x-.1055613458*c.y-.0638541728*c.z,c.x-.0894841775*c.y-1.2914855480*c.z); l=l*l*l; return vec3(4.0767416621*l.x-3.3077115913*l.y+.2309699292*l.z,-1.2684380046*l.x+2.6097574011*l.y-.3413193965*l.z,-.0041960863*l.x-.7034186147*l.y+1.7076147010*l.z);}
vec3 grade(vec3 c){
  c*=exp2(u_postExp);
  c*=vec3(1.+u_temp*.25-u_tint*.05,1.+u_tint*.18,1.-u_temp*.25-u_tint*.05);
  if(abs(u_okL-1.)+abs(u_okC-1.)+abs(u_okCon-1.)+abs(u_okH)>1e-3){vec3 k=toOk(max(c,0.)); k.x=pow(max(k.x,0.),1./u_okCon)*u_okL; float cs=cos(u_okH),sn=sin(u_okH); k.yz=mat2(cs,sn,-sn,cs)*k.yz*u_okC; c=max(fromOk(k),0.);}
  c=vec3(dot(c,u_mixR),dot(c,u_mixG),dot(c,u_mixB));
  vec3 lc=log2(max(c,1e-5)/.18); c=.18*exp2(lc*(1.+u_contrast));
  float l=lum(c); float s=1.+u_sat; float satNow=(max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b)))/max(max(c.r,max(c.g,c.b)),1e-4);
  s+=u_vib*(1.-satNow); c=l+(c-l)*max(s,0.);
  if(abs(u_hue)>1e-3){vec3 k=toOk(max(c,0.)); float cs=cos(u_hue),sn=sin(u_hue); k.yz=mat2(cs,sn,-sn,cs)*k.yz; c=max(fromOk(k),0.);}
  return c;
}
vec3 ldrGrade(vec3 c){
  vec3 lift=(u_lift/.2158-1.)*.12, gain=u_gain/.2158, gam=u_gamma/.2158;
  c=c*gain+lift*(1.-c); c=pow(max(c,0.),1./max(gam,vec3(.05)));
  if(u_lut>0.){vec3 lk=c; float l=lum(c);
    if(is(u_lut,1.)) lk=pow(c,vec3(1.08,1.,.92))*vec3(1.03,1.,.94)+vec3(.02,.01,0.);
    if(is(u_lut,2.)) lk=pow(c,vec3(.98,.95,1.02))*vec3(.98,1.02,1.03);
    if(is(u_lut,3.)) lk=mix(c,vec3(l),.6)*1.1-.04;
    if(is(u_lut,4.)) lk=c+vec3(.08,.01,-.06)*smoothstep(.3,.9,l)+vec3(-.05,.02,.07)*smoothstep(.5,.0,l);
    c=mix(c,clamp(lk,0.,1.),u_lutBlend);}
  return clamp(c,0.,1.);
}
const int GLY[10]=int[10](0,4,131200,14336,459200,4357252,22511061,11512810,20288345,15397934);
float glyph(int n,vec2 p){ivec2 q=ivec2(floor(p*5.)); if(q.x<0||q.y<0||q.x>4||q.y>4) return 0.; int b=q.x+q.y*5; return float((n>>b)&1);}
void main(){
  vec2 uv0=gl_FragCoord.xy/u_res; vec2 uv=uv0; float t=u_time;
  gF=u_dofAuto>.5?S0(u_dofPoint.xy).a:u_dofFocus;
  bool by=u_bypass>.5;
  if(!by){
    if(u_under>.5) uv+=vec2(sin(uv.y*30.+t*2.),cos(uv.x*25.+t*1.7))*.002;
    if(u_scan>0.){float r=u_scanDir>.5?uv.x:uv.y; float j=hash(vec2(floor(r*u_res.y*.5),floor(t*max(u_scanFreq,.1)*4.)))*2.-1.; j*=step(1.-u_scan*1.5,abs(j)); if(u_scanDir>.5) uv.y+=j*u_scan*.06; else uv.x+=j*u_scan*.06;}
    if(u_block>0.){vec2 bl=floor(uv*u_res/(u_blockSize*6.)); float n=hash(bl+floor(t*(2.+u_blockSpeed*20.))); if(n>1.-u_block*.25) uv.x+=(hash(bl*1.7+floor(t*7.))-.5)*.15;}
    if(u_analog>.5&&hash(vec2(floor(t*20.*u_analogSpeed+1.)))>u_analogJit) uv.x+=(hash(vec2(uv.y*80.,t))-.5)*.01;
    if(u_dist!=0.){vec2 d=uv-.5; uv=.5+d*(1.-u_dist*.35*dot(d,d)*4.)/(1.+max(u_dist,0.)*.25);}
    if(u_crt>.5){vec2 d=uv-.5; uv=.5+d*(1.+dot(d,d)*.18);}
    if(u_pix>0.){float sz=mix(4.,48.,u_pix); vec2 cell=vec2(sz*u_pixRatio,sz)/u_res; uv=(floor(uv/cell)+.5)*cell;}
    if(u_frost>0.){float e=length(uv0-.5)*1.4; float f=smoothstep(1.-u_frost,1.2-u_frost*.6,e+fbm(uv0*8.)*.35); uv+=(vec2(fbm(uv0*20.),fbm(uv0*20.+5.))-.5)*.04*u_frostDist*f;}
    if(u_drops>0.){vec2 q=uv0*vec2(u_res.x/u_res.y,1.)*7.; q.y+=t*.05; vec2 c=floor(q); vec2 f=fract(q)-.5-(vec2(hash(c),hash(c+4.))-.5)*.6; float r=.12+.18*hash(c+9.); float on=step(1.-u_drops*.55,hash(c+floor(t*.15+hash(c)*5.))); float d=length(f*vec2(1.,1.3)); if(d<r&&on>.5) uv+=f*.12;}
  }
  vec3 c; float split=by?0.:u_ca*.012+u_disp*.012+u_rgb+(u_crt>.5?u_crtFringe*.003:0.);
  if(split>0.){vec2 d=uv-.5; vec2 off=d*(u_ca*.03+u_disp*.03)+vec2(u_crtFringe*.002*u_crt,0.);
    if(u_rgb>0.){float a=u_rgb*(is(u_rgbStyle,3.)?step(.5,fract(t*.7)):is(u_rgbStyle,5.)?sin(t*u_rgbSpeed*3.):1.)*(.6+.4*sin(t*u_rgbSpeed*2.)); off+=is(u_rgbDir,1.)?vec2(0.,a):is(u_rgbDir,2.)?vec2(a):vec2(a,0.);}
    c=vec3(hdr(uv+off).r,hdr(uv).g,hdr(uv-off).b);}
  else c=hdr(uv);
  vec3 base=c;
  if(!by){
    // sharpening: the anti-aliasing's own (TAA, CTAA, FSR3 RCAS) and the Sharpen effect
    float sa=u_aaSharp+u_sharp; if(sa>0.){vec2 tx=1./u_res; vec3 nb=(S0(uv+vec2(tx.x,0)).rgb+S0(uv-vec2(tx.x,0)).rgb+S0(uv+vec2(0,tx.y)).rgb+S0(uv-vec2(0,tx.y)).rgb)*.25; vec3 dd=c-nb; if(lum(abs(dd))>u_sharpThr*.1) c=max(c+dd*sa,0.);}
    // bloom and lens
    vec2 buv=uv; vec3 b1=texture(t_b1,buv).rgb, b2=texture(t_b2,buv).rgb;
    vec3 bloom=(b1*.6+b2*(.4+u_bloomDiff*.08))*u_bloomCol;
    if(u_dirt>0.) bloom*=1.+u_dirt*smoothstep(.45,.8,fbm(uv0*6.))*1.5;
    c+=bloom*u_bloom;
    if(u_flare>0.){vec3 f=vec3(0.); for(int i=-6;i<=6;i++){vec2 o2=u_flareVert>.5?vec2(0.,float(i)*.03):vec2(float(i)*.05,0.); f+=texture(t_b2,uv+o2).rgb;} c+=f/13.*u_flareCol*u_flare*3.;}
    if(u_shafts>0.&&u_shaftsPos.z>.5){vec2 sp=u_shaftsPos.xy; vec2 d=(uv-sp); float acc=0.; for(int i=0;i<28;i++){vec2 p=uv-d*float(i)/28.*min(u_shaftsLen*.6,1.); vec4 s=S0(p); acc+=s.a>500.?max(lum(s.rgb)-u_shaftsThr,0.):0.;}
      c+=u_shaftsCol*acc/28.*u_shafts*smoothstep(u_shaftsRad*1.2,0.,length(d*vec2(u_res.x/u_res.y,1.)));}
    if(u_sunFlare>0.&&u_sunScr.z>.5){vec2 sp=u_sunScr.xy; vec2 a=vec2(u_res.x/u_res.y,1.); vec2 d=(uv0-sp)*a; float r=length(d);
      vec3 f=vec3(1.,.9,.75)*(exp(-r*r/(u_sunDisk*u_sunDisk*.02+1e-4))*2.+pow(max(0.,1.-abs(sin(atan(d.y,d.x)*6.))),20.)*exp(-r*4.)*u_sunRays*.15);
      for(int i=1;i<=4;i++){vec2 g=(vec2(.5)-sp)*float(i)*.55; float gr=length((uv0-sp-g)*a); f+=vec3(.5,.7,1.)*smoothstep(.04+.02*float(i),.0,gr)*.15;}
      f+=vec3(.6,.8,1.)*smoothstep(.02,0.,abs(r-.35))*.15; c+=f*u_sunFlare*1.5;}
    // exposure
    if(u_ae>.5){float avg=texture(t_ae,vec2(.5)).r; c*=exp2(clamp(log2(.18*u_aeComp)-avg,u_aeMin,u_aeMax));}
    if(u_cg>.5) c=grade(c);
    if(u_dofShow>.5&&u_dof>.5) c=vec3(cocAt(S0(uv).a)/max(u_dofMax,1.));
  } else c+=texture(t_b1,uv).rgb*.04;
  // tonemap
  vec3 m;
  if(by||is(u_tonemap,2.)) m=aces(c); else if(is(u_tonemap,0.)) m=clamp(c,0.,1.); else if(is(u_tonemap,1.)) m=neutral(c); else if(is(u_tonemap,3.)) m=agx(c,u_agxLook); else m=pbrNeutral(c);
  if(!by){
    if(u_cg>.5) m=ldrGrade(m);
    if(u_clip>.5){float l=lum(m); if(l<u_clipLo) m=vec3(0.,.3,1.); if(max(m.r,max(m.g,m.b))>u_clipHi) m=vec3(1.,.1,.1);}
    if(u_edge>.5){vec2 tx=u_edgeW/u_res; float l0=lum(S0(uv).rgb),l1=lum(S0(uv+tx).rgb),l2=lum(S0(uv+vec2(tx.x,-tx.y)).rgb),l3=lum(S0(uv+vec2(-tx.x,tx.y)).rgb),l4=lum(S0(uv-tx).rgb);
      float e=is(u_edgeAlg,0.)?abs(l0-l1)+abs(l2-l3):abs(l1-l4)+abs(l2-l3)*(is(u_edgeAlg,2.)?1.3:1.); e=smoothstep(.05,.3,e/(.2+l0));
      if(is(u_edgeAlg,3.)) m=mix(mix(u_edgeBg,m,u_edgeFade),m*u_edgeBright*2.+vec3(.1),e); else m=mix(mix(u_edgeBg,m,u_edgeFade),u_edgeCol,e);}
    if(u_ascii>.5){float cs=6.*u_asciiScale; vec2 cell=floor(gl_FragCoord.xy/cs); vec2 f=fract(gl_FragCoord.xy/cs); vec3 sc=aces(S0((cell+.5)*cs/u_res).rgb); int g=int(clamp(lum(sc)*10.,0.,9.)); vec3 a=sc*u_asciiTint*glyph(GLY[g],f); m=mix(m,a,u_asciiBlend);}
    if(u_pix>0.&&is(u_pixShape,6.)){float sz=mix(4.,48.,u_pix); vec2 f=fract(gl_FragCoord.xy/vec2(sz*u_pixRatio,sz))-.5; m=mix(u_pixBg,m,smoothstep(u_pixLed*.5,u_pixLed*.5-.08,length(f)));}
    else if(u_pix>0.&&is(u_pixShape,1.)){float sz=mix(4.,48.,u_pix); vec2 f=fract(gl_FragCoord.xy/vec2(sz*u_pixRatio,sz))-.5; m*=smoothstep(.52,.45,length(f));}
    if(u_crt>.5){m*=1.-u_crtScan*.45*(.5+.5*sin(gl_FragCoord.y*3.14159*.66)); vec3 bl=aces(S0(uv-vec2(.004,0.)).rgb); m=mix(m,vec3(bl.r,m.g,(m.b+bl.b)*.5),u_crtBleed*.6); vec2 d=abs(uv-.5)*2.; m*=smoothstep(1.,.96,max(d.x,d.y));}
    if(u_vig>0.){vec2 d=(uv0-u_vigCtr.xy)*2.; if(u_vigRounded>.5) d.x*=u_res.x/u_res.y; d=pow(abs(d),vec2(mix(1.,2.5,1.-u_vigRound)));
      float v=pow(clamp(1.-dot(d,d)*u_vig*.6,0.,1.),u_vigSm*4.+.3); m=mix(u_vigCol,m,v);}
    if(u_leak>0.){float a=t*u_leakSpeed*.2; vec2 p1=vec2(.1+.2*sin(a),.9),p2=vec2(.95,.2+.3*cos(a*1.3)); vec3 lk=vec3(1.,.2,.05)*u_leakRYB.x*smoothstep(.7,0.,length(uv0-p1))+vec3(1.,.75,.2)*u_leakRYB.y*smoothstep(.6,0.,length(uv0-p2))+vec3(.2,.4,1.)*u_leakRYB.z*smoothstep(.5,0.,length(uv0-vec2(.5,-.1)));
      m=1.-(1.-m)*(1.-lk*u_leak);}
    if(u_rain>0.){vec2 q=gl_FragCoord.xy/u_res.y; q.x+=q.y*u_rainWind.x*.3; float r=0.; for(int i=0;i<3;i++){float sc=60.+float(i)*45.; vec2 g=vec2(q.x*sc,q.y*sc*.08/u_rainLen+t*(3.+float(i))*u_rainWind.z*2.); vec2 c=floor(g); float h=hash(c+float(i)*13.);
      r+=step(1.-u_rain*.22,h)*smoothstep(.1*u_rainSize,0.,abs(fract(g.x)-.5))*smoothstep(0.,.3,fract(g.y))*smoothstep(1.,.6,fract(g.y));} m+=vec3(.55,.6,.65)*r*.35;}
    if(u_snowfall>0.){vec2 q=gl_FragCoord.xy/u_res.y; float s=0.; for(int i=0;i<4;i++){float sc=8.+float(i)*6.; vec2 g=q*sc+vec2(sin(t*.5+float(i))*u_snowWind*2.+t*u_snowWind,t*u_snowSpeed*(1.+float(i)*.3)*1.5); vec2 c=floor(g); vec2 f=fract(g)-.5-(vec2(hash(c),hash(c+3.))-.5)*.7;
      s+=step(1.-u_snowfall*.7,hash(c+float(i)*7.))*smoothstep(.06-float(i)*.01,.0,length(f));} m=mix(m,vec3(.95),clamp(s,0.,1.)*.9);}
    if(u_frost>0.){float e=length(uv0-.5)*1.4; float f=smoothstep(1.-u_frost,1.2-u_frost*.6,e+fbm(uv0*8.)*.35); m=mix(m,u_frostTint*(.85+.15*fbm(uv0*40.)),f*u_frostOp);}
    if(u_drops>0.&&u_dropsBlur>0.) m=mix(m,u_dropsFog,.08*u_dropsBlur);
    if(u_under>.5) m=m*vec3(.55,.85,.95)+vec3(0.,.03,.06);
    if(u_analog>.5){float n=hash(gl_FragCoord.xy+fract(t*u_analogSpeed*10.)); m=mix(m,vec3(n),u_analogFade*.25);}
    if(u_grain>0.){float g=hash(floor(gl_FragCoord.xy/(1.+u_grainSize*2.))+fract(t)*91.)-.5; vec3 gc=u_grainCol>.5?vec3(g,hash(gl_FragCoord.yx+fract(t)*31.)-.5,g):vec3(g); m+=gc*u_grain*.25*mix(1.,1.-lum(m),u_grainLum);}
    if(u_tiltPrev>.5&&u_tilt>0.){float y=abs((uv0.y-.5-u_tiltOff*.5)*2.); if(y<u_tiltArea*.04) m=mix(m,vec3(1.,.4,.3),.18);}
  }
  o=vec4(pow(clamp(m,0.,1.),vec3(1./2.2)),1.);
}`;

// ------------------------------------------------------------------ WebGL plumbing
const R = { w: 1280, h: 720, fov: 50 * D2R, ok: false, quality: 1 };
let gl, progs = {}, slots = null, uniData = null, uniCount = 0;
let quad, texFmt;
let fb = {};
let frame = 0, lastT = 0, histIdx = 0, aeIdx = 0, resetHistory = true;

function layoutUniforms() {
  const sample = uniformValues({ dt: 0.016 });
  const names = Object.keys(sample);
  slots = {}; let slot = 0;
  for (const n of names) if (Array.isArray(sample[n])) slots[n] = { s: slot++, v: true };
  let sc = 0;
  for (const n of names) if (!Array.isArray(sample[n])) { slots[n] = { s: slot + (sc >> 2), c: sc & 3 }; sc++; }
  uniCount = slot + Math.ceil(sc / 4);
  uniData = new Float32Array(uniCount * 4);
  return `uniform vec4 U[${uniCount}];\n` + names.map(n => slots[n].v ? `#define ${n} U[${slots[n].s}].xyz` : `#define ${n} U[${slots[n].s}].${'xyzw'[slots[n].c]}`).join('\n');
}
function fillUniforms(t) {
  const v = uniformValues(t);
  for (const n in slots) {
    const s = slots[n], x = v[n];
    if (s.v) { uniData[s.s * 4] = x[0]; uniData[s.s * 4 + 1] = x[1]; uniData[s.s * 4 + 2] = x[2] || 0; }
    else uniData[s.s * 4 + s.c] = x;
  }
}
function compile(fsBody, defs, name) {
  const vs = `#version 300 es\nin vec2 p; void main(){gl_Position=vec4(p,0.,1.);}`;
  const fs = `#version 300 es\nprecision highp float;precision highp int;\n${defs}\n${COMMON}\n${fsBody}`;
  const mk = (type, src) => { const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(name + ': ' + gl.getShaderInfoLog(s)); return s; };
  const pr = gl.createProgram();
  gl.attachShader(pr, mk(gl.VERTEX_SHADER, vs)); gl.attachShader(pr, mk(gl.FRAGMENT_SHADER, fs));
  gl.bindAttribLocation(pr, 0, 'p'); gl.linkProgram(pr);
  if (!gl.getProgramParameter(pr, gl.LINK_STATUS)) throw new Error(name + ': ' + gl.getProgramInfoLog(pr));
  pr.loc = n => { pr._l = pr._l || {}; if (!(n in pr._l)) pr._l[n] = gl.getUniformLocation(pr, n); return pr._l[n]; };
  return pr;
}
function target(w, h, linear) {
  const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t);
  gl.texImage2D(gl.TEXTURE_2D, 0, texFmt.internal, w, h, 0, gl.RGBA, texFmt.type, null);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, linear ? gl.LINEAR : gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, linear ? gl.LINEAR : gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  const f = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, f);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0);
  return { t, f, w, h };
}
function free(x) { if (x) { gl.deleteTexture(x.t); gl.deleteFramebuffer(x.f); } }

function initRenderer(canvas) {
  gl = canvas.getContext('webgl2', { antialias: false, preserveDrawingBuffer: false });
  if (!gl) return 'This browser has no WebGL2, so the picture cannot be drawn. The window still works.';
  const half = gl.getExtension('EXT_color_buffer_float') || gl.getExtension('EXT_color_buffer_half_float');
  texFmt = half ? { internal: gl.RGBA16F, type: gl.HALF_FLOAT } : { internal: gl.RGBA8, type: gl.UNSIGNED_BYTE };
  try {
    const defs = layoutUniforms();
    progs.scene = compile(SCENE_FS, defs, 'scene');
    progs.resolve = compile(RESOLVE_FS, defs, 'resolve');
    progs.bright = compile(BRIGHT_FS, defs, 'bright');
    progs.blur = compile(BLUR_FS, defs, 'blur');
    progs.adapt = compile(ADAPT_FS, defs, 'adapt');
    progs.post = compile(POST_FS, defs, 'post');
  } catch (e) { console.error(e); return 'The picture could not be drawn on this GPU (' + String(e.message).slice(0, 120) + '). The window still works.'; }
  quad = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, quad);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  fb.ae = [target(1, 1, false), target(1, 1, false)];
  R.ok = true;
  return null;
}

function internalScale() {
  if (val('AntiAliasing', 'Mode') !== 'FSR3' || S.bypass) return 1;
  return ({ '1.0x': 1, '1.3x': 1.3, '1.5x': 1.5, '1.7x': 1.7, '2x': 2, '3x': 3 })[val('AntiAliasing', 'FsrQuality')];
}
function ensureTargets() {
  const W = Math.round(R.w * R.quality), Hh = Math.round(R.h * R.quality);
  const sc = internalScale();
  const cw = Math.max(1, Math.round(W / sc)), ch = Math.max(1, Math.round(Hh / sc));
  if (fb.W !== W || fb.H !== Hh) {
    ['hist0', 'hist1', 'b1', 'b1t', 'b2', 'b2t'].forEach(k => free(fb[k]));
    fb.hist0 = target(W, Hh, true); fb.hist1 = target(W, Hh, true);
    fb.b1 = target(W >> 2, Hh >> 2, true); fb.b1t = target(W >> 2, Hh >> 2, true);
    fb.b2 = target(W >> 3, Hh >> 3, true); fb.b2t = target(W >> 3, Hh >> 3, true);
    fb.W = W; fb.H = Hh; resetHistory = true;
  }
  if (!fb.cur || fb.cur.w !== cw || fb.cur.h !== ch) { free(fb.cur); fb.cur = target(cw, ch, true); resetHistory = true; }
}
function pass(pr, out, tex, extra) {
  gl.useProgram(pr);
  gl.bindFramebuffer(gl.FRAMEBUFFER, out ? out.f : null);
  gl.viewport(0, 0, out ? out.w : gl.drawingBufferWidth, out ? out.h : gl.drawingBufferHeight);
  gl.uniform4fv(pr.loc('U'), uniData);
  let unit = 0;
  for (const name in (tex || {})) { gl.activeTexture(gl.TEXTURE0 + unit); gl.bindTexture(gl.TEXTURE_2D, tex[name].t); gl.uniform1i(pr.loc(name), unit); unit++; }
  for (const name in (extra || {})) { const v = extra[name]; if (typeof v === 'number') gl.uniform1f(pr.loc(name), v); else if (v.length === 2) gl.uniform2fv(pr.loc(name), v); else gl.uniform3fv(pr.loc(name), v); }
  gl.drawArrays(gl.TRIANGLES, 0, 3);
}
const HALTON = Array.from({ length: 16 }, (_, i) => { const h = (b, n) => { let f = 1, r = 0; while (n > 0) { f /= b; r += f * (n % b); n = Math.floor(n / b); } return r; }; return [h(2, i + 1) - 0.5, h(3, i + 1) - 0.5]; });

function drawFrame(now) {
  if (!R.ok) return;
  const dt = lastT ? Math.min(0.1, (now - lastT) / 1000) : 0.016; lastT = now;
  ensureTargets();
  fillUniforms({ dt });
  const mode = val('AntiAliasing', 'Mode');
  const temporal = !S.bypass && ['TAA', 'CTAA', 'FSR3'].includes(mode);
  const jit = temporal ? HALTON[frame % 16] : [0, 0];
  const b = camBasis(), time = now / 1000;
  // 1. the scene, at the render size
  pass(progs.scene, fb.cur, null, { u_res: [fb.cur.w, fb.cur.h], u_time: time, u_camPos: b.pos, u_fw: b.fw, u_rt: b.right, u_up: b.up, u_tanf: Math.tan(R.fov / 2), u_jit: jit });
  // 2. resolve to the display size: temporal accumulation, or the edge filter of FXAA/SMAA
  const hin = histIdx ? fb.hist1 : fb.hist0, hout = histIdx ? fb.hist0 : fb.hist1;
  let blend = 1;
  if (temporal && !resetHistory) {
    const still = mode === 'TAA' ? S.vals.AntiAliasing.TaaStationaryBlending : mode === 'CTAA' ? 1 - 1 / S.vals.AntiAliasing.CtaaStability : 0.9;
    blend = cam.moved > 0 ? (mode === 'TAA' ? 1 - S.vals.AntiAliasing.TaaMotionBlending : 0.35) : 1 - still;
    blend = Math.max(blend, 0.04);
  }
  const edgeAA = S.bypass ? 0 : mode === 'FXAA' ? (S.vals.AntiAliasing.FxaaFast ? 0.6 : 0.8) : mode === 'SMAA' ? [0.6, 0.85, 1][S.vals.AntiAliasing.SmaaQuality] : 0;
  pass(progs.resolve, hout, { t_cur: fb.cur, t_hist: hin }, { u_res: [hout.w, hout.h], u_cres: [fb.cur.w, fb.cur.h], u_blend: blend, u_edgeAA: edgeAA });
  histIdx ^= 1; resetHistory = false;
  // 3. bloom chain and exposure
  const bl = S.vals.Bloom, std = val('Bloom', 'Engine') === 'Standard';
  pass(progs.bright, fb.b1, { t_src: hout }, { u_res: [fb.b1.w, fb.b1.h], u_thr: std ? bl.Threshold : bl.BThreshold, u_knee: std ? bl.SoftKnee : 0.5 });
  // Diffusion widens the kernel; a negative anamorphic ratio stretches it sideways, a positive one upwards.
  const ana = std ? bl.AnamorphicRatio : 0, spread = std ? bl.Diffusion / 7 : 1;
  const bx = spread * (1 + Math.max(-ana, 0) * 2), by = spread * (1 + Math.max(ana, 0) * 2);
  pass(progs.blur, fb.b1t, { t_src: fb.b1 }, { u_res: [fb.b1.w, fb.b1.h], u_dir: [bx, 0] });
  pass(progs.blur, fb.b1, { t_src: fb.b1t }, { u_res: [fb.b1.w, fb.b1.h], u_dir: [0, by] });
  pass(progs.blur, fb.b2t, { t_src: fb.b1 }, { u_res: [fb.b2.w, fb.b2.h], u_dir: [bx * 2, 0] });
  pass(progs.blur, fb.b2, { t_src: fb.b2t }, { u_res: [fb.b2.w, fb.b2.h], u_dir: [0, by * 2] });
  const ae = S.vals.AutoExposure, prog = val('AutoExposure', 'Adaptation') === 'Progressive';
  pass(progs.adapt, fb.ae[aeIdx ^ 1], { t_src: hout, t_prev: fb.ae[aeIdx] }, { u_dt: dt, u_up: prog ? ae.SpeedUp : 0, u_down: prog ? ae.SpeedDown : 0 });
  aeIdx ^= 1;
  // 4. everything else, to the screen
  pass(progs.post, null, { t_col: hout, t_b1: fb.b1, t_b2: fb.b2, t_ae: fb.ae[aeIdx] }, { u_res: [gl.drawingBufferWidth, gl.drawingBufferHeight], u_time: time });
  frame++;
  cam.moved = Math.max(0, cam.moved - 1);
  cam.vel[0] *= 0.6; cam.vel[1] *= 0.6;
}

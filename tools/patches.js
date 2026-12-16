// Source changes to the ported PPv2 runtime, applied by port.js after the namespace move.
//
// This is what replaces Graphics' Harmony transpilers: the runtime is our own code now, so a fix is
// an edit to it. Each patch names one file, an exact piece of upstream text that must occur ONCE,
// and what it becomes. port.js stops if a piece is missing or ambiguous, so a package upgrade that
// moves the code fails loudly here instead of silently dropping a fix.

'use strict';

module.exports = [
  // ---- Depth of Field: the patched shader and the resolution fix ---------------------------------
  //
  // Paired with unity/PPSBundle/Assets/DOF, the shader Graphics ships as defaultdof.unity3d. It takes
  // a runtime bokeh tap count (a Vogel disk instead of the baked 16/22/43/71-tap tables) and
  // expresses its texel-sized margins at a reference resolution.
  //
  // Stock PPv2 sizes the lens by the real screen height and caps the CoC in real pixels, so the same
  // settings blur half as much at 4K as at 1080p. Here both are expressed at 1080, so the blur
  // covers the same fraction of the frame at any resolution. The DoF buffers themselves stay at the
  // real resolution - only the lens and the cap move. (Graphics' transpiler also swapped the
  // context.height feeding the buffer allocation, which made them 1920x540 at 4K.)
  {
    file: 'Effects/DepthOfField.cs',
    why: 'sample count for the Vogel disk',
    find: '        public KernelSizeParameter kernelSize = new KernelSizeParameter { value = KernelSize.Medium };\n',
    replace: '        public KernelSizeParameter kernelSize = new KernelSizeParameter { value = KernelSize.Medium };\n' +
      '\n' +
      '        /// <summary>\n' +
      '        /// HS2: bokeh taps per pixel for the patched shader\'s Vogel disk. More removes the dotted\n' +
      '        /// look of a large blur at the cost of GPU time; below 4 the baked kernel of\n' +
      '        /// <see cref="kernelSize"/> is used instead.\n' +
      '        /// </summary>\n' +
      '        public FloatParameter sampleCount = new FloatParameter { value = 400f };\n',
  },
  {
    file: 'Effects/DepthOfField.cs',
    why: 'reference height and the patched shader\'s inputs',
    find: '        const float k_FilmHeight = 0.024f;\n',
    replace: '        const float k_FilmHeight = 0.024f;\n' +
      '\n' +
      '        // HS2: the screen height every size is expressed at, so the blur is resolution independent.\n' +
      '        const float k_ReferenceHeight = 1080f;\n' +
      '        static readonly int k_ReferenceTexelSize = Shader.PropertyToID("_DOFReferenceTexelSize");\n' +
      '        static readonly int k_ReferenceHalfTexelSize = Shader.PropertyToID("_DOFReferenceHalfTexelSize");\n' +
      '        static readonly int k_SampleCount = Shader.PropertyToID("_DOFSampleCount");\n',
  },
  {
    file: 'Effects/DepthOfField.cs',
    why: 'CoC cap at the reference height',
    find: '            return Mathf.Min(0.05f, radiusInPixels / screenHeight);\n',
    replace: '            return Mathf.Min(0.05f, radiusInPixels / k_ReferenceHeight); // HS2: was the real screen height\n',
  },
  {
    file: 'Effects/DepthOfField.cs',
    why: 'lens at the reference height',
    find: '            float scaledFilmHeight = k_FilmHeight * (context.height / 1080f);\n',
    replace: '            float scaledFilmHeight = k_FilmHeight * (k_ReferenceHeight / 1080f); // HS2: was context.height\n',
  },
  {
    file: 'Effects/DepthOfField.cs',
    why: 'feed the patched shader',
    find: '            sheet.properties.SetFloat(ShaderIDs.RcpAspect, 1f / aspect);\n',
    replace: '            sheet.properties.SetFloat(ShaderIDs.RcpAspect, 1f / aspect);\n' +
      '\n' +
      '            // HS2: what Assets/DOF/DepthOfField.hlsl reads on top of the stock inputs.\n' +
      '            float referenceWidth = k_ReferenceHeight * aspect;\n' +
      '            sheet.properties.SetVector(k_ReferenceTexelSize, new Vector4(1f / referenceWidth, 1f / k_ReferenceHeight, referenceWidth, k_ReferenceHeight));\n' +
      '            sheet.properties.SetVector(k_ReferenceHalfTexelSize, new Vector4(2f / referenceWidth, 2f / k_ReferenceHeight, referenceWidth * 0.5f, k_ReferenceHeight * 0.5f));\n' +
      '            sheet.properties.SetFloat(k_SampleCount, settings.sampleCount.value < 4f ? 0f : Mathf.Max(16f, settings.sampleCount.value));\n',
  },
  // ---- Ambient Occlusion (MSVO): captures larger than the screen ---------------------------------
  //
  // MSVO's occlusion radius is fixed in pixels, so a capture rendered at several times the screen's
  // size got tighter, fainter AO than the viewport. Graphics fixed it with Harmony transpilers on
  // MultiScaleVO; here the runtime is ours, so the same fix is in its source: such a render runs MSVO
  // at the screen's resolution (the pyramid, the depth copy and the AO texture), and the AO is
  // filtered up. Nothing changes for a render no taller than the screen.
  {
    file: 'Effects/MultiScaleVO.cs',
    why: 'base size of the pyramid when pinned',
    find:
      '            // Base size\n' +
      '#if UNITY_2017_3_OR_NEWER\n' +
      '            m_ScaledWidths[0] = camera.scaledPixelWidth * (RuntimeUtilities.isSinglePassStereoEnabled ? 2 : 1);\n' +
      '            m_ScaledHeights[0] = camera.scaledPixelHeight;\n' +
      '#else\n' +
      '            m_ScaledWidths[0] = camera.pixelWidth * (RuntimeUtilities.isSinglePassStereoEnabled ? 2 : 1);\n' +
      '            m_ScaledHeights[0] = camera.pixelHeight;\n' +
      '#endif\n',
    replace:
      '            // Base size\n' +
      '            if (m_PinnedSize.x > 0)\n' +
      '            {\n' +
      '                // HS2: a render larger than the screen runs at the screen\'s size (see m_PinnedSize).\n' +
      '                m_ScaledWidths[0] = m_PinnedSize.x;\n' +
      '                m_ScaledHeights[0] = m_PinnedSize.y;\n' +
      '            }\n' +
      '            else\n' +
      '            {\n' +
      '#if UNITY_2017_3_OR_NEWER\n' +
      '            m_ScaledWidths[0] = camera.scaledPixelWidth * (RuntimeUtilities.isSinglePassStereoEnabled ? 2 : 1);\n' +
      '            m_ScaledHeights[0] = camera.scaledPixelHeight;\n' +
      '#else\n' +
      '            m_ScaledWidths[0] = camera.pixelWidth * (RuntimeUtilities.isSinglePassStereoEnabled ? 2 : 1);\n' +
      '            m_ScaledHeights[0] = camera.pixelHeight;\n' +
      '#endif\n' +
      '            }\n',
  },
  {
    file: 'Effects/MultiScaleVO.cs',
    why: 'depth copied by UV when pinned',
    find:
      '                if (!RuntimeUtilities.IsResolvedDepthAvailable(camera))\n',
    replace:
      '                // HS2: pinned, the depth must be resampled to the pyramid by UV. The resolved depth is\n' +
      '                // read by integer coordinates at its native size, so a smaller dispatch would see a corner.\n' +
      '                if (m_PinnedSize.x > 0 || !RuntimeUtilities.IsResolvedDepthAvailable(camera))\n',
  },
  {
    file: 'Effects/MultiScaleVO.cs',
    why: 'pin helper',
    find:
      '        void CheckAOTexture(PostProcessRenderContext context)\n' +
      '        {\n' +
      '            bool AOUpdateNeeded = m_AmbientOnlyAO == null || !m_AmbientOnlyAO.IsCreated() || m_AmbientOnlyAO.width != context.width || m_AmbientOnlyAO.height != context.height;\n',
    replace:
      '        // HS2: MSVO\'s occlusion radius is fixed in pixels (kScreenspaceDiameter in PushRenderCommands),\n' +
      '        // so a capture rendered larger than the screen gets tighter, fainter AO than the viewport\n' +
      '        // shows. Such a render runs MSVO at the screen\'s resolution instead, as Graphics\' Harmony fix\n' +
      '        // did, and its AO is filtered up. Zero (unpinned) in every other case, where nothing changes.\n' +
      '        Vector2Int m_PinnedSize;\n' +
      '\n' +
      '        static Vector2Int PinnedSize(PostProcessRenderContext context)\n' +
      '        {\n' +
      '            if (RuntimeUtilities.isSinglePassStereoEnabled || Screen.height <= 0 || context.height <= Screen.height)\n' +
      '                return Vector2Int.zero;\n' +
      '            float scale = Screen.height / (float)context.height;\n' +
      '            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(context.width * scale)), Screen.height);\n' +
      '        }\n' +
      '\n' +
      '        void CheckAOTexture(PostProcessRenderContext context)\n' +
      '        {\n' +
      '            m_PinnedSize = PinnedSize(context);\n' +
      '            int aoWidth = m_PinnedSize.x > 0 ? m_PinnedSize.x : context.width;\n' +
      '            int aoHeight = m_PinnedSize.x > 0 ? m_PinnedSize.y : context.height;\n' +
      '            bool AOUpdateNeeded = m_AmbientOnlyAO == null || !m_AmbientOnlyAO.IsCreated() || m_AmbientOnlyAO.width != aoWidth || m_AmbientOnlyAO.height != aoHeight;\n',
  },
  {
    file: 'Effects/MultiScaleVO.cs',
    why: 'AO texture at the pinned size',
    find:
      '                m_AmbientOnlyAO = new RenderTexture(context.width, context.height, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)\n' +
      '                {\n' +
      '                    hideFlags = HideFlags.DontSave,\n' +
      '                    filterMode = FilterMode.Point,\n',
    replace:
      '                m_AmbientOnlyAO = new RenderTexture(aoWidth, aoHeight, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)\n' +
      '                {\n' +
      '                    hideFlags = HideFlags.DontSave,\n' +
      '                    filterMode = m_PinnedSize.x > 0 ? FilterMode.Bilinear : FilterMode.Point,   // HS2: smaller than what samples it\n',
  },
  {
    file: 'Effects/ScalableAO.cs',
    why: 'blur reference scale for the AO shader',
    find:
      '            sheet.properties.SetVector(ShaderIDs.AOColor, Color.white - m_Settings.color.value);\n',
    replace:
      '            sheet.properties.SetVector(ShaderIDs.AOColor, Color.white - m_Settings.color.value);\n' +
      '\n' +
      '            // HS2: the AO shader (unity/PPSBundle/Assets/AO, Graphics\' fix) steps its blur and\n' +
      '            // composition by this, so a render larger than the screen blurs as far across the picture\n' +
      '            // as the viewport does. One for every render no taller than the screen.\n' +
      '            float referenceScale = Screen.height > 0 && context.height > Screen.height ? context.height / (float)Screen.height : 1f;\n' +
      '            sheet.properties.SetVector(Shader.PropertyToID("_AOReferenceScale"), new Vector4(referenceScale, referenceScale, 1f / referenceScale, 1f / referenceScale));\n',
  },
  // ---- Effect discovery: an assembly that loads only in part -----------------------------------
  //
  // The layer finds its effects by scanning every loaded assembly's types, and upstream drops a whole
  // assembly when GetTypes() throws. This plugin's assembly carries the decal scripts, one of which
  // implements an interface from Hooah; without Hooah that one type fails to load, and upstream would
  // then lose every effect of the plugin. The types that did load are kept instead.
  {
    file: 'Utils/RuntimeUtilities.cs',
    why: 'keep the loadable types of a partly loading assembly',
    find:
      '                        try\n' +
      '                        {\n' +
      '                            innerTypes = t.GetTypes();\n' +
      '                        }\n' +
      '                        catch {}\n',
    replace:
      '                        try\n' +
      '                        {\n' +
      '                            innerTypes = t.GetTypes();\n' +
      '                        }\n' +
      '                        catch (ReflectionTypeLoadException e)\n' +
      '                        {\n' +
      '                            // HS2: keep the types that did load. One type whose dependency is missing (a decal\n' +
      '                            // script needing Hooah) must not drop every effect of its assembly, ours included.\n' +
      '                            innerTypes = e.Types.Where(x => x != null).ToArray();\n' +
      '                        }\n' +
      '                        catch {}\n',
  },
  // ---- Color Grading: PBR Neutral ---------------------------------------------------------------
  //
  // Khronos PBR Neutral as a fifth tone mapper, baked into the HDR grading LUT like ACES and Neutral.
  // Its kernel is in our Lut3DBaker.compute (unity/PPSBundle/Assets/Grading), which the bundle ships
  // instead of the package's (resourceOverrides below). Graphics had to share Custom's kernel and
  // swap the baker through reflection, because its PPv2 was compiled; here it is one more case.
  {
    file: 'Effects/ColorGrading.cs',
    why: 'PBR Neutral tone mapper',
    find: '        /// This method offers a fully parametric, artist-friendly tonemapper.\n' +
      '        /// </summary>\n' +
      '        Custom\n',
    replace: '        /// This method offers a fully parametric, artist-friendly tonemapper.\n' +
      '        /// </summary>\n' +
      '        Custom,\n' +
      '\n' +
      '        /// <summary>\n' +
      '        /// HS2: Khronos PBR Neutral. Keeps base colours as authored up to the highlights, which it\n' +
      '        /// compresses with little hue shift. Graded in linear space like Neutral.\n' +
      '        /// </summary>\n' +
      '        PBRNeutral\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'PBR Neutral kernel',
    find: '                    case Tonemapper.Custom: kernel = compute.FindKernel("KGenLut3D_CustomTonemap");\n' +
      '                        break;\n',
    replace: '                    case Tonemapper.Custom: kernel = compute.FindKernel("KGenLut3D_CustomTonemap");\n' +
      '                        break;\n' +
      '                    case Tonemapper.PBRNeutral: kernel = compute.FindKernel("KGenLut3D_PBRNeutralTonemap"); // HS2\n' +
      '                        break;\n',
  },
  // ---- Color Grading: AgX ------------------------------------------------------------------------
  //
  // AgX as a sixth tone mapper. Its view transform is a table (one of the looks in agx.unity3d, made
  // from Blender by tools/agx_looks.py), which the baker samples at the end of the grade - so AgX
  // takes PPv2's own grading before it like ACES does, and needs neither External mode nor the two
  // full-screen passes Graphics put around it. The look is handed over in externalLut, which HDR mode
  // has no other use for.
  //
  // The bake's grid holds the look's own texels, so a neutral bake is the table exactly. The looks
  // are 65 a side (tools/agx_looks.py makes them from Blender) and are baked at that. A coarser table
  // - the 32 of the LUTs this started with - is baked with one texel between each two (63): on PPv2's
  // 33 the bake of a 32 table was an interpolation of it, measured at up to 24 steps of 255 off in
  // the shadows.
  //
  // And the bake is finer than PPv2's for every tone mapper, 65 instead of 33: the grade has steeper
  // things in it now than PPv2's own (vibrance multiplies saturation by up to four and stops at
  // zero), and between the texels of a 33 grid that was up to 41 steps of 255 off. 65 holds the 33
  // grid's texels and one between each two; it is 275,000 colours a frame, an eighth of a 1080p pass.
  {
    file: 'Effects/ColorGrading.cs',
    why: 'a finer HDR bake',
    find: '        const int k_Lut3DSize = 33;\n',
    replace: '        const int k_Lut3DSize = 65; // HS2: was 33\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'AgX tone mapper',
    find: '        PBRNeutral\n',
    replace: '        PBRNeutral,\n' +
      '\n' +
      '        /// <summary>\n' +
      '        /// HS2: AgX, as one of its looks: a 32^3 table in <see cref="ColorGrading.externalLut"/>, sampled\n' +
      '        /// at the end of the grade. Graded in linear space like Neutral.\n' +
      '        /// </summary>\n' +
      '        AgX\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'AgX kernel',
    find: '                    case Tonemapper.PBRNeutral: kernel = compute.FindKernel("KGenLut3D_PBRNeutralTonemap"); // HS2\n' +
      '                        break;\n',
    replace: '                    case Tonemapper.PBRNeutral: kernel = compute.FindKernel("KGenLut3D_PBRNeutralTonemap"); // HS2\n' +
      '                        break;\n' +
      '                    case Tonemapper.AgX: // HS2: without a look there is nothing to map with\n' +
      '                        kernel = compute.FindKernel(settings.externalLut.value != null ? "KGenLut3D_AgXTonemap" : "KGenLut3D_NoTonemap");\n' +
      '                        break;\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'AgX look and the size of the bake',
    find: '                cmd.SetComputeVectorParam(compute, "_Size", new Vector4(k_Lut3DSize, 1f / (k_Lut3DSize - 1f), 0f, 0f));\n',
    replace: '                int lutSize = m_InternalLogLut.width; // HS2: the look\'s size for AgX, see CheckInternalLogLut\n' +
      '                cmd.SetComputeVectorParam(compute, "_Size", new Vector4(lutSize, 1f / (lutSize - 1f), 0f, 0f));\n' +
      '                if (settings.tonemapper.value == Tonemapper.AgX && settings.externalLut.value != null)\n' +
      '                {\n' +
      '                    var look = settings.externalLut.value;\n' +
      '                    cmd.SetComputeTextureParam(compute, kernel, "_AgxLut", look);\n' +
      '                    cmd.SetComputeVectorParam(compute, "_AgxLutParams", new Vector4(1f / look.width, look.width - 1f, 0f, 0f));\n' +
      '                }\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'dispatch over the size of the bake',
    find: '                int groupSize = Mathf.CeilToInt(k_Lut3DSize / 4f);\n',
    replace: '                int groupSize = Mathf.CeilToInt(lutSize / 4f); // HS2\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'the bake at the AgX look\'s size',
    find: '            if (m_InternalLogLut == null || !m_InternalLogLut.IsCreated())\n' +
      '            {\n' +
      '                RuntimeUtilities.Destroy(m_InternalLogLut);\n' +
      '\n' +
      '                var format = GetLutFormat();\n' +
      '                m_InternalLogLut = new RenderTexture(k_Lut3DSize, k_Lut3DSize, 0, format, RenderTextureReadWrite.Linear)\n',
    replace: '            // HS2: an AgX look is baked on a grid that holds the look\'s own texels: its own size when it\n' +
      '            // is as fine as the bake (the looks made from Blender are 65), else one texel between each two.\n' +
      '            int size = settings.tonemapper.value == Tonemapper.AgX && settings.externalLut.value != null\n' +
      '                ? (settings.externalLut.value.width >= k_Lut3DSize ? settings.externalLut.value.width : settings.externalLut.value.width * 2 - 1)\n' +
      '                : k_Lut3DSize;\n' +
      '            if (m_InternalLogLut == null || !m_InternalLogLut.IsCreated() || m_InternalLogLut.width != size)\n' +
      '            {\n' +
      '                RuntimeUtilities.Destroy(m_InternalLogLut);\n' +
      '\n' +
      '                var format = GetLutFormat();\n' +
      '                m_InternalLogLut = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)\n',
  },
  {
    file: 'Effects/ColorGrading.cs',
    why: 'the bake\'s depth',
    find: '                    volumeDepth = k_Lut3DSize,\n',
    replace: '                    volumeDepth = size, // HS2\n',
  },
  // CTAA's supersampling needs no patch to the layer: the doubled target is put on screen by a camera
  // of its own (Effects/CTAA.cs, CtaaPresenter), through unity/PPSBundle/Assets/CTAA/Downscale2x.shader
  // - a 2x2 box, because a bilinear blit reads only a diagonal of the four source texels per pixel
  // (measured on the owner's frame: a face went from 13.97 to 5.53 of high-frequency energy with a
  // bilinear copy, and held 9.32 with the box).
];

// Resources taken from this repo instead of the package: PostProcessResources field -> asset path
// inside unity/PPSBundle. ResourceMap.g.cs and the bundle list use these paths.
module.exports.resourceOverrides = {
  'shaders.depthOfField': 'Assets/DOF/DepthOfField.shader',
  'computeShaders.lut3DBaker': 'Assets/Grading/Lut3DBaker.compute',
  // Graphics' ScalableAO (its AmbientOcclusionResolutionFix), which widens the blur on large renders.
  'shaders.scalableAO': 'Assets/AO/ScalableAO.shader',
};

// Assets of our own the bundle carries on top of the package's resources. ResourceLoader.cs loads
// these by path. The FSR3 upscaler's compute shaders are the Unity 2018.4 versions Graphics ships in
// fsr3upscaler.unity3d (constants read from structured buffers), without the FSR2 ones.
const fsr3 = 'Assets/FSR/ffx_fsr3upscaler_';
// CTAA, as a post-processing effect rather than a component on the camera (see Effects/CTAA.cs): the
// two Livenda passes, the one that accumulates over frames and the one that sharpens the resolve.
// CTAA_Enhance_PC is optional - the effect runs without it - but the look's sharpness values are for it.
const ctaa = 'Assets/CTAA/';
module.exports.extraBundleAssets = [
  'prepare_inputs_pass', 'luma_pyramid_pass', 'shading_change_pyramid_pass', 'shading_change_pass',
  'prepare_reactivity_pass', 'luma_instability_pass', 'accumulate_pass', 'rcas_pass',
  'autogen_reactive_pass', 'tcr_autogen_pass', 'debug_view_pass',
].map(n => fsr3 + n + '.compute').concat([
  ctaa + 'CTAA_PC.shader',
  ctaa + 'CTAA_Enhance_PC.shader',
  ctaa + 'Downscale2x.shader',
]);

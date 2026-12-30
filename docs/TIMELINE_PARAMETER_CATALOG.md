# Timeline — danh mục tham số stable

Sinh từ mã nguồn bằng `tools/timeline-inventory`. Giá trị mặc định/phạm vi là biểu thức nguồn, không phải giá trị đang chạy trong Studio.
Không lọc theo tab đang mở, trạng thái bật/tắt, Advanced hoặc điều kiện hiển thị. Mỗi dòng là một loại đích; đích object có thể có nhiều track theo từng object.

Tổng: **1203** dòng / **62** module instances; {'candidate': 1145, 'adapter': 22, 'exclude': 35, 'alias': 1}.

Quy ước: `candidate` = dự kiến hỗ trợ, chưa kiểm chứng runtime; `adapter` = cần xử lý riêng; `alias` = dùng đích gốc; `exclude` = không đưa vào animation.
Xem JSON để có đầy đủ options, biểu thức điều kiện, khai báo, ghi chú và nguồn. `linear` không có nghĩa mọi slider phải nội suy tuyến tính: Timeline curve cung cấp factor; adapter cần clamp/ràng buộc giá trị.

## Environment Lighting (`Ambient`) — 7

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Source` / Source | ChoiceParam<Source> | scene | candidate / step | Source.Sky | Normal | [Environment.cs:32](../src/HS2PostProcessing/Modules/Environment.cs#L32) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 8f | Normal | [Environment.cs:34](../src/HS2PostProcessing/Modules/Environment.cs#L34) |
| `SkyColor` / Sky | ColorParam | scene | candidate / color | ColorParam.Rgb(0x8AA8D0) | Conditional | [Environment.cs:35](../src/HS2PostProcessing/Modules/Environment.cs#L35) |
| `HorizonColor` / Horizon | ColorParam | scene | candidate / color | ColorParam.Rgb(0xA8A8A0) | Conditional | [Environment.cs:36](../src/HS2PostProcessing/Modules/Environment.cs#L36) |
| `GroundColor` / Ground | ColorParam | scene | candidate / color | ColorParam.Rgb(0x504840) | Conditional | [Environment.cs:37](../src/HS2PostProcessing/Modules/Environment.cs#L37) |
| `Color` / Color | ColorParam | scene | candidate / color | ColorParam.Rgb(0x6A6E78) | Conditional | [Environment.cs:38](../src/HS2PostProcessing/Modules/Environment.cs#L38) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Environment.cs:31](../src/HS2PostProcessing/Modules/Environment.cs#L31) |

## Ambient Occlusion (`AmbientOcclusion`) — 12

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Mode` / Mode | ChoiceParam<AmbientOcclusionMode> | scene | candidate / step | AmbientOcclusionMode.MultiScaleVolumetricObscurance | Normal | [AmbientOcclusion.cs:24](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L24) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.5f; 0f … 4f | Normal | [AmbientOcclusion.cs:28](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L28) |
| `Thickness` / Thickness | FloatParam | scene | candidate / linear | 1f; 1f … 10f | Conditional | [AmbientOcclusion.cs:29](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L29) |
| `Radius` / Radius | FloatParam | scene | candidate / linear | 0.25f; 0.01f … 10f | Conditional | [AmbientOcclusion.cs:32](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L32) |
| `Quality` / Quality | ChoiceParam<AmbientOcclusionQuality> | scene | candidate / step | AmbientOcclusionQuality.Medium | Conditional | [AmbientOcclusion.cs:34](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L34) |
| `DirectLighting` / Direct Lighting | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [AmbientOcclusion.cs:38](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L38) |
| `Color` / Color | ColorParam | scene | candidate / color | Color.black | Advanced | [AmbientOcclusion.cs:40](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L40) |
| `AmbientOnly` / Ambient Only | BoolParam | scene | candidate / step | true | Advanced | [AmbientOcclusion.cs:41](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L41) |
| `NoiseFilterTolerance` / Noise Filter Tolerance | FloatParam | scene | candidate / linear | 0f; -8f … 0f | Advanced, Conditional | [AmbientOcclusion.cs:44](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L44) |
| `BlurTolerance` / Blur Tolerance | FloatParam | scene | candidate / linear | -4.6f; -8f … -1f | Advanced, Conditional | [AmbientOcclusion.cs:46](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L46) |
| `UpsampleTolerance` / Upsample Tolerance | FloatParam | scene | candidate / linear | -12f; -12f … -1f | Advanced, Conditional | [AmbientOcclusion.cs:48](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L48) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | true | Normal | [AmbientOcclusion.cs:23](../src/HS2PostProcessing/Modules/AmbientOcclusion.cs#L23) |

## Amplify Occlusion (`AmplifyOcclusion`) — 28

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `ApplyMethod` / Apply | ChoiceParam<Method> | scene | candidate / step | Method.BeforeLighting | Normal | [OcclusionEngines.cs:74](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L74) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [OcclusionEngines.cs:77](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L77) |
| `Tint` / Tint | ColorParam | scene | candidate / color | Color.black | Normal | [OcclusionEngines.cs:78](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L78) |
| `Radius` / Radius | FloatParam | scene | candidate / linear | 2f; 0f … 32f | Normal | [OcclusionEngines.cs:79](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L79) |
| `PowerExponent` / Power | FloatParam | scene | candidate / linear | 1.8f; 0f … 16f | Normal | [OcclusionEngines.cs:80](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L80) |
| `Bias` / Bias | FloatParam | scene | candidate / linear | 0.05f; 0f … 0.99f | Normal | [OcclusionEngines.cs:81](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L81) |
| `Thickness` / Thickness | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [OcclusionEngines.cs:82](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L82) |
| `SampleCount` / Samples | ChoiceParam<SampleCountLevel> | scene | candidate / step | SampleCountLevel.High | Normal | [OcclusionEngines.cs:83](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L83) |
| `PerPixelNormals` / Normals | ChoiceParam<AmplifyOcclusionEffect.PerPixelNormalSource> | scene | candidate / step | AmplifyOcclusionEffect.PerPixelNormalSource.Camera | Advanced | [OcclusionEngines.cs:86](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L86) |
| `Downsample` / Downsample | BoolParam | scene | candidate / step | true | Advanced | [OcclusionEngines.cs:90](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L90) |
| `CacheAware` / Cache Aware | BoolParam | scene | candidate / step | true | Advanced | [OcclusionEngines.cs:91](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L91) |
| `MultiBounce` / Multi Bounce | BoolParam | scene | candidate / step | true | Normal | [OcclusionEngines.cs:92](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L92) |
| `FadeEnabled` / Distance Fade | BoolParam | scene | candidate / step | false | Normal | [OcclusionEngines.cs:94](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L94) |
| `FadeStart` / Start | FloatParam | scene | candidate / linear | 100f; 0f … 1000f | Conditional | [OcclusionEngines.cs:96](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L96) |
| `FadeLength` / Length | FloatParam | scene | candidate / linear | 50f; 0f … 1000f | Conditional | [OcclusionEngines.cs:97](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L97) |
| `FadeToIntensity` / Intensity | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Conditional | [OcclusionEngines.cs:98](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L98) |
| `FadeToTint` / Tint | ColorParam | scene | candidate / color | Color.black | Conditional | [OcclusionEngines.cs:99](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L99) |
| `FadeToRadius` / Radius | FloatParam | scene | candidate / linear | 2f; 0f … 32f | Conditional | [OcclusionEngines.cs:100](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L100) |
| `FadeToPowerExponent` / Power | FloatParam | scene | candidate / linear | 1f; 0f … 16f | Conditional | [OcclusionEngines.cs:101](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L101) |
| `FadeToThickness` / Thickness | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [OcclusionEngines.cs:102](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L102) |
| `BlurEnabled` / Blur | BoolParam | scene | candidate / step | true | Normal | [OcclusionEngines.cs:104](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L104) |
| `BlurRadius` / Blur Radius | FloatParam | scene | candidate / linear | 3f; 1f … 4f | Conditional | [OcclusionEngines.cs:105](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L105) |
| `BlurPasses` / Blur Passes | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Conditional | [OcclusionEngines.cs:106](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L106) |
| `BlurSharpness` / Blur Sharpness | FloatParam | scene | candidate / linear | 15f; 0f … 20f | Conditional | [OcclusionEngines.cs:107](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L107) |
| `FilterEnabled` / Temporal Filter | BoolParam | scene | candidate / step | true | Normal | [OcclusionEngines.cs:108](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L108) |
| `FilterBlending` / Blending | FloatParam | scene | candidate / linear | 0.8f; 0f … 1f | Conditional | [OcclusionEngines.cs:110](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L110) |
| `FilterResponse` / Response | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [OcclusionEngines.cs:111](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L111) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [OcclusionEngines.cs:73](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L73) |

## Analog Noise (`AnalogNoise`) — 4

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Speed` / Speed | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Glitch.cs:205](../src/HS2PostProcessing/Modules/Glitch.cs#L205) |
| `Fading` / Fading | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Glitch.cs:206](../src/HS2PostProcessing/Modules/Glitch.cs#L206) |
| `JitterThreshold` / Bright Jitter | FloatParam | scene | candidate / linear | 0.8f; 0f … 1f | Normal | [Glitch.cs:207](../src/HS2PostProcessing/Modules/Glitch.cs#L207) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Glitch.cs:204](../src/HS2PostProcessing/Modules/Glitch.cs#L204) |

## Anti-aliasing (`AntiAliasing`) — 37

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Mode` / Mode | ChoiceParam<Mode> | scene | candidate / step | smaa | Normal | [AntiAliasing.cs:92](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L92) |
| `SmaaQuality` / Quality | ChoiceParam<SubpixelMorphologicalAntialiasing.Quality> | scene | candidate / step | SubpixelMorphologicalAntialiasing.Quality.High | Conditional | [AntiAliasing.cs:97](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L97) |
| `FxaaFast` / Fast Mode | BoolParam | scene | candidate / step | false | Conditional | [AntiAliasing.cs:101](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L101) |
| `FxaaKeepAlpha` / Keep Alpha | BoolParam | scene | candidate / step | false | Advanced, Conditional | [AntiAliasing.cs:102](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L102) |
| `TaaSharpness` / Sharpness | FloatParam | scene | candidate / linear | 0.25f; 0f … 3f | Conditional | [AntiAliasing.cs:105](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L105) |
| `TaaMotionBlending` / Motion Blend | FloatParam | scene | candidate / linear | 0.85f; 0f … 1f | Conditional | [AntiAliasing.cs:107](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L107) |
| `TaaJitterSpread` / Jitter | FloatParam | scene | candidate / linear | 0.75f; 0.1f … 1f | Conditional | [AntiAliasing.cs:109](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L109) |
| `TaaStationaryBlending` / Still Blend | FloatParam | scene | candidate / linear | 0.95f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:111](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L111) |
| `FsrQuality` / Scale | ChoiceParam<Fsr3Upscaler.QualityMode> | scene | candidate / step | Fsr3Upscaler.QualityMode.NativeAA | Conditional | [AntiAliasing.cs:114](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L114) |
| `FsrSharpen` / Sharpen | BoolParam | scene | candidate / step | true | Conditional | [AntiAliasing.cs:124](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L124) |
| `FsrSharpness` / Sharpness | FloatParam | scene | candidate / linear | 0.8f; 0f … 1f | Conditional | [AntiAliasing.cs:125](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L125) |
| `FsrReactive` / Reactive Mask | BoolParam | scene | candidate / step | true | Conditional | [AntiAliasing.cs:126](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L126) |
| `FsrReactiveScale` / Reactive Scale | FloatParam | scene | candidate / linear | 0.5f; 0f … 2f | Advanced, Conditional | [AntiAliasing.cs:131](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L131) |
| `FsrReactiveCutoff` / Reactive Cutoff | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:132](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L132) |
| `FsrReactiveBinary` / Reactive Value | FloatParam | scene | candidate / linear | 0.9f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:133](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L133) |
| `FsrReactiveTonemap` / Reactive: Tonemap | BoolParam | scene | candidate / step | true | Advanced, Conditional | [AntiAliasing.cs:134](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L134) |
| `FsrReactiveInverseTonemap` / Reactive: Inverse Tonemap | BoolParam | scene | candidate / step | false | Advanced, Conditional | [AntiAliasing.cs:135](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L135) |
| `FsrReactiveThreshold` / Reactive: Threshold | BoolParam | scene | candidate / step | true | Advanced, Conditional | [AntiAliasing.cs:136](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L136) |
| `FsrReactiveComponentsMax` / Reactive: Components Max | BoolParam | scene | candidate / step | true | Advanced, Conditional | [AntiAliasing.cs:137](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L137) |
| `FsrTransparency` / Transparency & Composition | BoolParam | scene | candidate / step | false | Advanced, Conditional | [AntiAliasing.cs:138](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L138) |
| `FsrTcThreshold` / TC Threshold | FloatParam | scene | candidate / linear | 0.05f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:141](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L141) |
| `FsrTcScale` / TC Scale | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Advanced, Conditional | [AntiAliasing.cs:142](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L142) |
| `FsrTcReactiveScale` / TC Reactive Scale | FloatParam | scene | candidate / linear | 5f; 0f … 10f | Advanced, Conditional | [AntiAliasing.cs:143](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L143) |
| `FsrTcReactiveMax` / TC Reactive Max | FloatParam | scene | candidate / linear | 0.9f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:144](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L144) |
| `FsrVelocityFactor` / Velocity Factor | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced, Conditional | [AntiAliasing.cs:145](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L145) |
| `FsrAutoExposure` / Auto Exposure | BoolParam | scene | candidate / step | true | Advanced, Conditional | [AntiAliasing.cs:147](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L147) |
| `FsrPreExposure` / Pre-Exposure | FloatParam | scene | candidate / linear | 1f; 0.01f … 4f | Advanced, Conditional | [AntiAliasing.cs:148](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L148) |
| `FilterDithering` / Filter Dithering | BoolParam | scene | candidate / step | true | Advanced, Conditional | [AntiAliasing.cs:153](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L153) |
| `CtaaTemporalStability` / Stability | FloatParam | scene | candidate / linear | 6f; 3f … 16f | Conditional | [AntiAliasing.cs:157](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L157) |
| `CtaaHdrResponse` / HDR Response | FloatParam | scene | candidate / linear | 1.2f; 0.001f … 4f | Conditional | [AntiAliasing.cs:158](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L158) |
| `CtaaEdgeResponse` / Edge Response | FloatParam | scene | candidate / linear | 0.5f; 0f … 2f | Conditional | [AntiAliasing.cs:159](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L159) |
| `CtaaAdaptiveSharpness` / Sharpness | FloatParam | scene | candidate / linear | 0.2f; 0f … 1.5f | Conditional | [AntiAliasing.cs:160](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L160) |
| `CtaaTemporalJitterScale` / Jitter | FloatParam | scene | candidate / linear | 0.475f; 0f … 0.5f | Conditional | [AntiAliasing.cs:161](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L161) |
| `CtaaSupersample` / Supersampling Mode | ChoiceParam<CtaaMode> | scene | candidate / step | CtaaMode.Standard | Conditional | [AntiAliasing.cs:167](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L167) |
| `CtaaSupersampleScreen` / Supersample Captures | BoolParam | scene | candidate / step | false | Conditional | [AntiAliasing.cs:172](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L172) |
| `CtaaStage` / Resolve | ChoiceParam<CtaaStage> | scene | candidate / step | CtaaStage.AfterStack | Advanced, Conditional | [AntiAliasing.cs:186](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L186) |
| `Msaa` / MSAA | ChoiceParam<Msaa> | scene | candidate / step | Msaa.Off | Normal | [AntiAliasing.cs:192](../src/HS2PostProcessing/Modules/AntiAliasing.cs#L192) |

## ASCII (`Ascii`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Stage` / Stage | ChoiceParam<Stage> | scene | candidate / step | Stage.AfterGrading | Normal | [Stylize.cs:247](../src/HS2PostProcessing/Modules/Stylize.cs#L247) |
| `Tint` / Tint | ColorParam | scene | candidate / color | Color.white | Normal | [Stylize.cs:249](../src/HS2PostProcessing/Modules/Stylize.cs#L249) |
| `BlendRatio` / Blend | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Stylize.cs:250](../src/HS2PostProcessing/Modules/Stylize.cs#L250) |
| `Scale` / Char Size | FloatParam | scene | candidate / linear | 1f; 0.5f … 10f | Normal | [Stylize.cs:251](../src/HS2PostProcessing/Modules/Stylize.cs#L251) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:246](../src/HS2PostProcessing/Modules/Stylize.cs#L246) |

## Atmospheric Fog (`AtmosphericFog`) — 27

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Density` / Density | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Normal | [AtmosphericFog.cs:50](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L50) |
| `MinDistance` / Start | FloatParam | scene | candidate / linear | 0f; -1f … 1000f | Normal | [AtmosphericFog.cs:51](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L51) |
| `SmoothLength` / Fade In | FloatParam | scene | candidate / linear | 1f; 0f … 100f | Normal | [AtmosphericFog.cs:52](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L52) |
| `AmbientColor` / Fog Color | ColorParam | scene | candidate / color | Color.white | Normal | [AtmosphericFog.cs:53](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L53) |
| `ProbeInfluence` / Probe Light | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [AtmosphericFog.cs:54](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L54) |
| `SunStrength` / Sun Strength | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Normal | [AtmosphericFog.cs:55](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L55) |
| `SunMode` / Sun Color | ChoiceParam<SunMode> | scene | candidate / step | SunMode.Multiply | Normal | [AtmosphericFog.cs:56](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L56) |
| `SunColor` / Color | ColorParam | scene | candidate / color | Color.white | Normal | [AtmosphericFog.cs:58](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L58) |
| `MinHeight` / Base | FloatParam | scene | candidate / linear | 0f; -100f … 1000f | Normal | [AtmosphericFog.cs:59](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L59) |
| `TransitionLength` / Fade Height | FloatParam | scene | candidate / linear | 100f; 0f … 1000f | Normal | [AtmosphericFog.cs:60](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L60) |
| `Phase` / Phase | FloatParam | scene | candidate / linear | -0.5f; -1f … 1f | Advanced | [AtmosphericFog.cs:61](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L61) |
| `PhaseW0` / Phase W0 | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced | [AtmosphericFog.cs:62](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L62) |
| `PhaseW1` / Phase W1 | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced | [AtmosphericFog.cs:63](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L63) |
| `SkyHandling` / Fog the Sky | BoolParam | scene | candidate / step | true | Advanced | [AtmosphericFog.cs:64](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L64) |
| `SkyPower` / Sky Power | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced, Conditional | [AtmosphericFog.cs:65](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L65) |
| `SkyFillRange` / Sky Range | VectorParam | scene | candidate / vector | new Vector3(0f, 1f, 0f) | Advanced, Conditional | [AtmosphericFog.cs:66](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L66) |
| `Noise` / Noise | BoolParam | scene | candidate / step | false | Normal | [AtmosphericFog.cs:67](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L67) |
| `NoiseDistance` / Max Distance | FloatParam | scene | candidate / linear | 500f; 0f … 1000f | Conditional | [AtmosphericFog.cs:68](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L68) |
| `NoiseSteps` / Steps | FloatParam | scene | candidate / linear | 32f; 1f … 128f | Conditional | [AtmosphericFog.cs:69](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L69) |
| `NoisePower` / Power | FloatParam | scene | candidate / linear | 1f; 0.01f … 16f | Conditional | [AtmosphericFog.cs:70](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L70) |
| `WindSpeed1` / Wind 1 Speed | FloatParam | scene | candidate / linear | 0f; 0f … 10f | Conditional | [AtmosphericFog.cs:71](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L71) |
| `WindDirection1` / Wind 1 Dir. | VectorParam | scene | candidate / vector | new Vector3(1f, 0f, 0f) | Advanced, Conditional | [AtmosphericFog.cs:72](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L72) |
| `WindScale1` / Wind 1 Scale | VectorParam | scene | candidate / vector | Vector3.one | Advanced, Conditional | [AtmosphericFog.cs:73](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L73) |
| `WindSpeed2` / Wind 2 Speed | FloatParam | scene | candidate / linear | 0f; 0f … 10f | Advanced, Conditional | [AtmosphericFog.cs:74](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L74) |
| `WindDirection2` / Wind 2 Dir. | VectorParam | scene | candidate / vector | new Vector3(0f, 0f, 1f) | Advanced, Conditional | [AtmosphericFog.cs:75](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L75) |
| `WindScale2` / Wind 2 Scale | VectorParam | scene | candidate / vector | Vector3.one | Advanced, Conditional | [AtmosphericFog.cs:76](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L76) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [AtmosphericFog.cs:49](../src/HS2PostProcessing/Modules/AtmosphericFog.cs#L49) |

## Aura 2 (`Aura`) — 24

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `UseDensity` / Density | BoolParam | scene | candidate / step | true | Normal | [Aura.cs:34](../src/HS2PostProcessing/Modules/Aura.cs#L34) |
| `Density` / Amount | FloatParam | scene | candidate / linear | 0.25f; 0f … 1f | Conditional | [Aura.cs:35](../src/HS2PostProcessing/Modules/Aura.cs#L35) |
| `UseScattering` / Scattering | BoolParam | scene | candidate / step | true | Normal | [Aura.cs:36](../src/HS2PostProcessing/Modules/Aura.cs#L36) |
| `Scattering` / Amount | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Aura.cs:37](../src/HS2PostProcessing/Modules/Aura.cs#L37) |
| `UseAmbientLighting` / Ambient Lighting | BoolParam | scene | candidate / step | true | Normal | [Aura.cs:38](../src/HS2PostProcessing/Modules/Aura.cs#L38) |
| `AmbientLightingStrength` / Strength | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Aura.cs:39](../src/HS2PostProcessing/Modules/Aura.cs#L39) |
| `UseColor` / Colour | BoolParam | scene | candidate / step | false | Normal | [Aura.cs:40](../src/HS2PostProcessing/Modules/Aura.cs#L40) |
| `Color` / Glow Colour | ColorParam | scene | candidate / color | Color.cyan * 0.5f | Conditional | [Aura.cs:41](../src/HS2PostProcessing/Modules/Aura.cs#L41) |
| `ColorStrength` / Strength | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Aura.cs:42](../src/HS2PostProcessing/Modules/Aura.cs#L42) |
| `UseTint` / Tint | BoolParam | scene | candidate / step | false | Normal | [Aura.cs:43](../src/HS2PostProcessing/Modules/Aura.cs#L43) |
| `Tint` / Tint Colour | ColorParam | scene | candidate / color | Color.yellow | Conditional | [Aura.cs:44](../src/HS2PostProcessing/Modules/Aura.cs#L44) |
| `TintStrength` / Strength | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Aura.cs:45](../src/HS2PostProcessing/Modules/Aura.cs#L45) |
| `UseExtinction` / Extinction | BoolParam | scene | candidate / step | false | Normal | [Aura.cs:46](../src/HS2PostProcessing/Modules/Aura.cs#L46) |
| `Extinction` / Amount | FloatParam | scene | candidate / linear | 0.75f; 0f … 1f | Conditional | [Aura.cs:47](../src/HS2PostProcessing/Modules/Aura.cs#L47) |
| `FarClipPlaneDistance` / Distance | FloatParam | scene | candidate / linear | 128f; 0f … 256f | Normal | [Aura.cs:48](../src/HS2PostProcessing/Modules/Aura.cs#L48) |
| `DepthBiasCoefficient` / Depth Bias | FloatParam | scene | candidate / linear | 0.35f; 0f … 1f | Normal | [Aura.cs:49](../src/HS2PostProcessing/Modules/Aura.cs#L49) |
| `EnableDenoisingFilter` / Denoise | BoolParam | scene | candidate / step | true | Normal | [Aura.cs:50](../src/HS2PostProcessing/Modules/Aura.cs#L50) |
| `DenoisingFilterRange` / Denoise Range | ChoiceParam<DenoisingFilterRange> | scene | candidate / step | DenoisingFilterRange.TwoNeighbours | Conditional | [Aura.cs:51](../src/HS2PostProcessing/Modules/Aura.cs#L51) |
| `EnableBlurFilter` / Blur | BoolParam | scene | candidate / step | true | Normal | [Aura.cs:54](../src/HS2PostProcessing/Modules/Aura.cs#L54) |
| `BlurFilterRange` / Blur Range | ChoiceParam<BlurFilterRange> | scene | candidate / step | BlurFilterRange.OneNeighbour | Conditional | [Aura.cs:55](../src/HS2PostProcessing/Modules/Aura.cs#L55) |
| `BlurFilterType` / Blur Type | ChoiceParam<BlurFilterType> | scene | candidate / step | BlurFilterType.Box | Conditional | [Aura.cs:58](../src/HS2PostProcessing/Modules/Aura.cs#L58) |
| `BlurFilterGaussianDeviation` / Gaussian Deviation | FloatParam | scene | candidate / linear | 0.0025f; 0f … 0.1f | Conditional | [Aura.cs:60](../src/HS2PostProcessing/Modules/Aura.cs#L60) |
| `DisplayVolumetricLightingBuffer` / Show Buffer | BoolParam | scene | candidate / step | false | Advanced | [Aura.cs:62](../src/HS2PostProcessing/Modules/Aura.cs#L62) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Aura.cs:33](../src/HS2PostProcessing/Modules/Aura.cs#L33) |

## Aura Lights (`AuraLights`) — 20

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Strength` / Strength | FloatParam | object | candidate / linear | 1f; 0f … 1f | Normal | [Aura.cs:135](../src/HS2PostProcessing/Modules/Aura.cs#L135) |
| `UseScattering` / Scattering | ChoiceParam<BooleanChoice> | object | candidate / step | BooleanChoice.Default | Normal | [Aura.cs:136](../src/HS2PostProcessing/Modules/Aura.cs#L136) |
| `OverrideScattering` / Own Scattering | BoolParam | object | candidate / step | false | Normal | [Aura.cs:138](../src/HS2PostProcessing/Modules/Aura.cs#L138) |
| `OverridingScattering` / Scattering | FloatParam | object | candidate / linear | 0.5f; 0f … 1f | Conditional | [Aura.cs:139](../src/HS2PostProcessing/Modules/Aura.cs#L139) |
| `ScatteringBias` / Scattering Bias | FloatParam | object | candidate / linear | 0f; -1f … 1f | Normal | [Aura.cs:140](../src/HS2PostProcessing/Modules/Aura.cs#L140) |
| `OverrideColor` / Own Colour | BoolParam | object | candidate / step | false | Normal | [Aura.cs:141](../src/HS2PostProcessing/Modules/Aura.cs#L141) |
| `OverridingColor` / Colour | ColorParam | object | candidate / color | Color.white | Conditional | [Aura.cs:142](../src/HS2PostProcessing/Modules/Aura.cs#L142) |
| `EnableOutOfPhaseColor` / Out of Phase Colour | BoolParam | object | candidate / step | false | Normal | [Aura.cs:143](../src/HS2PostProcessing/Modules/Aura.cs#L143) |
| `OutOfPhaseColorStrength` / Strength | FloatParam | object | candidate / linear | 0.1f; 0f … 1f | Conditional | [Aura.cs:144](../src/HS2PostProcessing/Modules/Aura.cs#L144) |
| `OutOfPhaseColor` / Colour | ColorParam | object | candidate / color | Color.cyan | Conditional | [Aura.cs:145](../src/HS2PostProcessing/Modules/Aura.cs#L145) |
| `UseShadow` / Shadows | BoolParam | object | candidate / step | true | Normal | [Aura.cs:146](../src/HS2PostProcessing/Modules/Aura.cs#L146) |
| `UseCookie` / Cookie | BoolParam | object | candidate / step | true | Normal | [Aura.cs:147](../src/HS2PostProcessing/Modules/Aura.cs#L147) |
| `CookieFalloffStart` / Cookie Start | FloatParam | object | candidate / linear | 0.1f; 0f … 1f | Advanced, Conditional | [Aura.cs:148](../src/HS2PostProcessing/Modules/Aura.cs#L148) |
| `CookieFalloffEnd` / Cookie End | FloatParam | object | candidate / linear | 0.25f; 0f … 1f | Advanced, Conditional | [Aura.cs:149](../src/HS2PostProcessing/Modules/Aura.cs#L149) |
| `CookieFalloffPower` / Cookie Power | FloatParam | object | candidate / linear | 2f; 0.1f … 10f | Advanced, Conditional | [Aura.cs:150](../src/HS2PostProcessing/Modules/Aura.cs#L150) |
| `DistanceFalloffThreshold` / Distance Threshold | FloatParam | object | candidate / linear | 0.5f; 0f … 1f | Advanced | [Aura.cs:151](../src/HS2PostProcessing/Modules/Aura.cs#L151) |
| `DistanceFalloffPower` / Distance Power | FloatParam | object | candidate / linear | 2f; 0.1f … 10f | Advanced | [Aura.cs:152](../src/HS2PostProcessing/Modules/Aura.cs#L152) |
| `AngularFalloffThreshold` / Angular Threshold | FloatParam | object | candidate / linear | 0.8f; 0f … 1f | Advanced | [Aura.cs:153](../src/HS2PostProcessing/Modules/Aura.cs#L153) |
| `AngularFalloffPower` / Angular Power | FloatParam | object | candidate / linear | 2f; 0.1f … 10f | Advanced | [Aura.cs:154](../src/HS2PostProcessing/Modules/Aura.cs#L154) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## Auto Exposure (`AutoExposure`) — 9

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Compensation` / Compensation | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [Lens.cs:21](../src/HS2PostProcessing/Modules/Lens.cs#L21) |
| `MinEV` / Darkest (EV) | FloatParam | scene | candidate / linear | -3f; -9f … 9f | Normal | [Lens.cs:22](../src/HS2PostProcessing/Modules/Lens.cs#L22) |
| `MaxEV` / Brightest (EV) | FloatParam | scene | candidate / linear | 3f; -9f … 9f | Normal | [Lens.cs:23](../src/HS2PostProcessing/Modules/Lens.cs#L23) |
| `Adaptation` / Adaptation | ChoiceParam<EyeAdaptation> | scene | candidate / step | EyeAdaptation.Progressive | Normal | [Lens.cs:24](../src/HS2PostProcessing/Modules/Lens.cs#L24) |
| `SpeedUp` / To Bright | FloatParam | scene | candidate / linear | 2f; 0f … 10f | Conditional | [Lens.cs:27](../src/HS2PostProcessing/Modules/Lens.cs#L27) |
| `SpeedDown` / To Dark | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Lens.cs:28](../src/HS2PostProcessing/Modules/Lens.cs#L28) |
| `FilterLow` / Ignore Darkest % | FloatParam | scene | candidate / linear | 50f; 1f … 99f | Advanced | [Lens.cs:29](../src/HS2PostProcessing/Modules/Lens.cs#L29) |
| `FilterHigh` / Ignore Above % | FloatParam | scene | candidate / linear | 95f; 1f … 99f | Advanced | [Lens.cs:31](../src/HS2PostProcessing/Modules/Lens.cs#L31) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Lens.cs:20](../src/HS2PostProcessing/Modules/Lens.cs#L20) |

## Bloom (`Bloom`) — 41

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Engine` / Engine | ChoiceParam<Engine> | scene | candidate / step | Engine.Standard | Normal | [Bloom.cs:46](../src/HS2PostProcessing/Modules/Bloom.cs#L46) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 20f | Conditional | [Bloom.cs:50](../src/HS2PostProcessing/Modules/Bloom.cs#L50) |
| `Threshold` / Threshold | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Conditional | [Bloom.cs:51](../src/HS2PostProcessing/Modules/Bloom.cs#L51) |
| `SoftKnee` / Soft Knee | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Bloom.cs:52](../src/HS2PostProcessing/Modules/Bloom.cs#L52) |
| `Diffusion` / Diffusion | FloatParam | scene | candidate / linear | 7f; 1f … 10f | Conditional | [Bloom.cs:53](../src/HS2PostProcessing/Modules/Bloom.cs#L53) |
| `Color` / Color | ColorParam | scene | candidate / color | Color.white | Conditional | [Bloom.cs:54](../src/HS2PostProcessing/Modules/Bloom.cs#L54) |
| `AnamorphicRatio` / Stretch | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Bloom.cs:55](../src/HS2PostProcessing/Modules/Bloom.cs#L55) |
| `Clamp` / Clamp | FloatParam | scene | candidate / linear | 65472f; 1f … 65472f | Advanced, Conditional | [Bloom.cs:57](../src/HS2PostProcessing/Modules/Bloom.cs#L57) |
| `FastMode` / Fast Mode | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Bloom.cs:58](../src/HS2PostProcessing/Modules/Bloom.cs#L58) |
| `BIntensity` / Intensity | FloatParam | scene | candidate / linear | 0.5f; 0f … 10f | Conditional | [Bloom.cs:60](../src/HS2PostProcessing/Modules/Bloom.cs#L60) |
| `BThreshold` / Threshold | FloatParam | scene | candidate / linear | 0.75f; 0f … 5f | Conditional | [Bloom.cs:61](../src/HS2PostProcessing/Modules/Bloom.cs#L61) |
| `DepthAtten` / Near Fade | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Conditional | [Bloom.cs:62](../src/HS2PostProcessing/Modules/Bloom.cs#L62) |
| `Antiflicker` / Antiflicker | BoolParam | scene | candidate / step | false | Conditional | [Bloom.cs:63](../src/HS2PostProcessing/Modules/Bloom.cs#L63) |
| `MaxBrightness` / Max Bright. | FloatParam | scene | candidate / linear | 1000f; 0f … 1000f | Advanced, Conditional | [Bloom.cs:64](../src/HS2PostProcessing/Modules/Bloom.cs#L64) |
| `Ultra` / Ultra | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Bloom.cs:65](../src/HS2PostProcessing/Modules/Bloom.cs#L65) |
| `Customize` / Per-Layer | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Bloom.cs:66](../src/HS2PostProcessing/Modules/Bloom.cs#L66) |
| `Weight0` / Layer 1 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Weight1` / Layer 2 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Weight2` / Layer 3 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Weight3` / Layer 4 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Weight4` / Layer 5 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Weight5` / Layer 6 | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:69](../src/HS2PostProcessing/Modules/Bloom.cs#L69) |
| `Boost0` / Boost 1 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `Boost1` / Boost 2 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `Boost2` / Boost 3 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `Boost3` / Boost 4 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `Boost4` / Boost 5 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `Boost5` / Boost 6 | FloatParam | scene | candidate / linear | 0f; 0f … 3f | Advanced, Conditional | [Bloom.cs:70](../src/HS2PostProcessing/Modules/Bloom.cs#L70) |
| `FlareIntensity` / Intensity | FloatParam | scene | candidate / linear | 0f; 0f … 10f | Conditional | [Bloom.cs:73](../src/HS2PostProcessing/Modules/Bloom.cs#L73) |
| `FlareThreshold` / Threshold | FloatParam | scene | candidate / linear | 0.75f; 0f … 5f | Conditional | [Bloom.cs:75](../src/HS2PostProcessing/Modules/Bloom.cs#L75) |
| `FlareSpread` / Spread | FloatParam | scene | candidate / linear | 1f; 0.1f … 2f | Conditional | [Bloom.cs:76](../src/HS2PostProcessing/Modules/Bloom.cs#L76) |
| `FlareTint` / Tint | ColorParam | scene | candidate / color | new Color(0.5f, 0.5f, 1f) | Conditional | [Bloom.cs:77](../src/HS2PostProcessing/Modules/Bloom.cs#L77) |
| `FlareVertical` / Vertical | BoolParam | scene | candidate / step | false | Conditional | [Bloom.cs:78](../src/HS2PostProcessing/Modules/Bloom.cs#L78) |
| `FlareDepthAtten` / Near Fade | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [Bloom.cs:79](../src/HS2PostProcessing/Modules/Bloom.cs#L79) |
| `FlareAntiflicker` / Antiflicker | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Bloom.cs:80](../src/HS2PostProcessing/Modules/Bloom.cs#L80) |
| `FlareUltra` / Ultra | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Bloom.cs:81](../src/HS2PostProcessing/Modules/Bloom.cs#L81) |
| `LensDirt` / Lens Dirt | FileParam | scene | adapter / asset-step | — | Normal | [Bloom.cs:83](../src/HS2PostProcessing/Modules/Bloom.cs#L83) |
| `DirtIntensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Bloom.cs:84](../src/HS2PostProcessing/Modules/Bloom.cs#L84) |
| `DirtThreshold` / Threshold | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Bloom.cs:85](../src/HS2PostProcessing/Modules/Bloom.cs#L85) |
| `DirtSpread` / Spread | FloatParam | scene | candidate / linear | 3f; 3f … 5f | Advanced, Conditional | [Bloom.cs:86](../src/HS2PostProcessing/Modules/Bloom.cs#L86) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | true | Normal | [Bloom.cs:45](../src/HS2PostProcessing/Modules/Bloom.cs#L45) |

## CRT Tube (`CRT`) — 4

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Bleeding` / Bleeding | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Stylize.cs:138](../src/HS2PostProcessing/Modules/Stylize.cs#L138) |
| `Fringing` / Fringing | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Stylize.cs:139](../src/HS2PostProcessing/Modules/Stylize.cs#L139) |
| `Scanline` / Scanlines | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [Stylize.cs:140](../src/HS2PostProcessing/Modules/Stylize.cs#L140) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:137](../src/HS2PostProcessing/Modules/Stylize.cs#L137) |

## Camera (`Camera`) — 12

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `RenderingPath` / Rendering Path | ChoiceParam<Path> | scene | candidate / step | Path.Game | Normal | [CameraRendering.cs:103](../src/HS2PostProcessing/Modules/CameraRendering.cs#L103) |
| `HDR` / HDR | BoolParam | scene | candidate / step | true | Normal | [CameraRendering.cs:107](../src/HS2PostProcessing/Modules/CameraRendering.cs#L107) |
| `Background` / Background | ChoiceParam<Background> | scene | candidate / step | Background.Game | Normal | [CameraRendering.cs:108](../src/HS2PostProcessing/Modules/CameraRendering.cs#L108) |
| `BackgroundColor` / Color | ColorParam | scene | candidate / color | ColorParam.Rgb(0x202226) | Conditional | [CameraRendering.cs:112](../src/HS2PostProcessing/Modules/CameraRendering.cs#L112) |
| `ClipPlanes` / Set Clip Planes | BoolParam | scene | candidate / step | false | Normal | [CameraRendering.cs:115](../src/HS2PostProcessing/Modules/CameraRendering.cs#L115) |
| `NearClip` / Near | FloatParam | scene | candidate / linear | 0.1f; 0.01f … 10f | Conditional | [CameraRendering.cs:116](../src/HS2PostProcessing/Modules/CameraRendering.cs#L116) |
| `FarClip` / Far | FloatParam | scene | candidate / linear | 1000f; 10f … 150000f | Conditional | [CameraRendering.cs:117](../src/HS2PostProcessing/Modules/CameraRendering.cs#L117) |
| `Fov` / Field of View | FloatParam | scene | candidate / linear | 23f; 1f … 179f | Normal | [CameraRendering.cs:118](../src/HS2PostProcessing/Modules/CameraRendering.cs#L118) |
| `PhysicalCamera` / Physical Camera | BoolParam | scene | candidate / step | false | Advanced | [CameraRendering.cs:124](../src/HS2PostProcessing/Modules/CameraRendering.cs#L124) |
| `DynamicResolution` / Dynamic Resolution | BoolParam | scene | candidate / step | false | Advanced | [CameraRendering.cs:125](../src/HS2PostProcessing/Modules/CameraRendering.cs#L125) |
| `OcclusionCulling` / Occlusion Culling | BoolParam | scene | candidate / step | true | Advanced | [CameraRendering.cs:126](../src/HS2PostProcessing/Modules/CameraRendering.cs#L126) |
| `DepthTexture` / Depth Texture | BoolParam | scene | candidate / step | false | Advanced | [CameraRendering.cs:127](../src/HS2PostProcessing/Modules/CameraRendering.cs#L127) |

## Chromatic Aberration (`ChromaticAberration`) — 4

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Normal | [Lens.cs:70](../src/HS2PostProcessing/Modules/Lens.cs#L70) |
| `Spectrum` / Fringe Colours | ListParam | scene | adapter / asset-step | "Default" | Normal | [Lens.cs:74](../src/HS2PostProcessing/Modules/Lens.cs#L74) |
| `FastMode` / Fast Mode | BoolParam | scene | candidate / step | false | Advanced | [Lens.cs:76](../src/HS2PostProcessing/Modules/Lens.cs#L76) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Lens.cs:69](../src/HS2PostProcessing/Modules/Lens.cs#L69) |

## Chromatic Distortion (`ChromaticDistortion`) — 4

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Distortion` / Distortion | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Normal | [Effects.cs:81](../src/HS2PostProcessing/Modules/Effects.cs#L81) |
| `Dispersion` / Dispersion | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [Effects.cs:82](../src/HS2PostProcessing/Modules/Effects.cs#L82) |
| `Fit` / Fit | BoolParam | scene | candidate / step | true | Advanced | [Effects.cs:83](../src/HS2PostProcessing/Modules/Effects.cs#L83) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Effects.cs:80](../src/HS2PostProcessing/Modules/Effects.cs#L80) |

## Show Clipping (`Clipping`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `ShowShadows` / Shadows | BoolParam | scene | candidate / step | true | Normal | [ColorExtras.cs:110](../src/HS2PostProcessing/Modules/ColorExtras.cs#L110) |
| `ShadowThreshold` / Shadow Limit | FloatParam | scene | candidate / linear | 0.001f; 0.001f … 0.1f | Conditional | [ColorExtras.cs:111](../src/HS2PostProcessing/Modules/ColorExtras.cs#L111) |
| `ShowHighlights` / Highlights | BoolParam | scene | candidate / step | true | Normal | [ColorExtras.cs:112](../src/HS2PostProcessing/Modules/ColorExtras.cs#L112) |
| `HighlightThreshold` / Highlight Limit | FloatParam | scene | candidate / linear | 0.95f; 0.9f … 1f | Conditional | [ColorExtras.cs:113](../src/HS2PostProcessing/Modules/ColorExtras.cs#L113) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ColorExtras.cs:109](../src/HS2PostProcessing/Modules/ColorExtras.cs#L109) |

## Color Grading (`ColorGrading`) — 62

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Mode` / Mode | ChoiceParam<Mode> | scene | candidate / step | Mode.HDR | Normal | [ColorGrading.cs:158](../src/HS2PostProcessing/Modules/ColorGrading.cs#L158) |
| `Tonemapper` / Tonemapper | ChoiceParam<ToneMapping> | scene | candidate / step | ToneMapping.ACES | Conditional | [ColorGrading.cs:171](../src/HS2PostProcessing/Modules/ColorGrading.cs#L171) |
| `Lut` / LUT | ListParam | scene | adapter / asset-step | "Default" | Conditional | [ColorGrading.cs:175](../src/HS2PostProcessing/Modules/ColorGrading.cs#L175) |
| `LutBlend` / LUT Blend | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [ColorGrading.cs:176](../src/HS2PostProcessing/Modules/ColorGrading.cs#L176) |
| `AgxLook` / Look | ListParam | scene | adapter / asset-step | "Base Contrast" | Conditional | [ColorGrading.cs:177](../src/HS2PostProcessing/Modules/ColorGrading.cs#L177) |
| `PostExposure` / Exposure | FloatParam | scene | candidate / linear | 0f; -5f … 5f | Conditional | [ColorGrading.cs:179](../src/HS2PostProcessing/Modules/ColorGrading.cs#L179) |
| `Contrast` / Contrast | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Normal | [ColorGrading.cs:180](../src/HS2PostProcessing/Modules/ColorGrading.cs#L180) |
| `Saturation` / Saturation | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Normal | [ColorGrading.cs:181](../src/HS2PostProcessing/Modules/ColorGrading.cs#L181) |
| `Brightness` / Brightness | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [ColorGrading.cs:182](../src/HS2PostProcessing/Modules/ColorGrading.cs#L182) |
| `HueShift` / Hue Shift | FloatParam | scene | candidate / linear | 0f; -180f … 180f | Normal | [ColorGrading.cs:183](../src/HS2PostProcessing/Modules/ColorGrading.cs#L183) |
| `Vibrance` / Vibrance | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [ColorGrading.cs:184](../src/HS2PostProcessing/Modules/ColorGrading.cs#L184) |
| `Temperature` / Temperature | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Normal | [ColorGrading.cs:185](../src/HS2PostProcessing/Modules/ColorGrading.cs#L185) |
| `Tint` / Tint | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Normal | [ColorGrading.cs:186](../src/HS2PostProcessing/Modules/ColorGrading.cs#L186) |
| `ColorBalanceMode` / Color Balance | ChoiceParam<Balance> | scene | candidate / step | Balance.LiftGammaGain | Conditional | [ColorGrading.cs:192](../src/HS2PostProcessing/Modules/ColorGrading.cs#L192) |
| `Lift` / Lift | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:196](../src/HS2PostProcessing/Modules/ColorGrading.cs#L196) |
| `LiftOffset` / Lift Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [ColorGrading.cs:197](../src/HS2PostProcessing/Modules/ColorGrading.cs#L197) |
| `Gamma` / Gamma | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:198](../src/HS2PostProcessing/Modules/ColorGrading.cs#L198) |
| `GammaOffset` / Gamma Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [ColorGrading.cs:199](../src/HS2PostProcessing/Modules/ColorGrading.cs#L199) |
| `Gain` / Gain | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:200](../src/HS2PostProcessing/Modules/ColorGrading.cs#L200) |
| `GainOffset` / Gain Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [ColorGrading.cs:201](../src/HS2PostProcessing/Modules/ColorGrading.cs#L201) |
| `AgxOffset` / Offset | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:206](../src/HS2PostProcessing/Modules/ColorGrading.cs#L206) |
| `AgxOffsetValue` / Offset Level | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Conditional | [ColorGrading.cs:207](../src/HS2PostProcessing/Modules/ColorGrading.cs#L207) |
| `AgxPower` / Power | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:208](../src/HS2PostProcessing/Modules/ColorGrading.cs#L208) |
| `AgxPowerValue` / Power Level | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [ColorGrading.cs:209](../src/HS2PostProcessing/Modules/ColorGrading.cs#L209) |
| `AgxSlope` / Slope | ColorParam | scene | candidate / color | Color.white | Conditional | [ColorGrading.cs:210](../src/HS2PostProcessing/Modules/ColorGrading.cs#L210) |
| `AgxSlopeValue` / Slope Level | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [ColorGrading.cs:211](../src/HS2PostProcessing/Modules/ColorGrading.cs#L211) |
| `ColorFilter` / Color Filter | ColorParam | scene | candidate / color | Color.white | Advanced | [ColorGrading.cs:213](../src/HS2PostProcessing/Modules/ColorGrading.cs#L213) |
| `GameCurves` / Game Tone Curves | BoolParam | scene | candidate / step | true | Advanced, Conditional | [ColorGrading.cs:214](../src/HS2PostProcessing/Modules/ColorGrading.cs#L214) |
| `MasterCurve` / Master | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `RedCurve` / Red | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `GreenCurve` / Green | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `BlueCurve` / Blue | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `HueVsHueCurve` / Hue vs Hue | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `HueVsSatCurve` / Hue vs Sat | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `SatVsSatCurve` / Sat vs Sat | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `LumVsSatCurve` / Lum vs Sat | CurveParam | scene | adapter / curve-adapter | — | Conditional | [ColorGrading.cs:221](../src/HS2PostProcessing/Modules/ColorGrading.cs#L221) |
| `MixerChannel` / Mixer Output | ChoiceParam<Channel> | scene | exclude / step | Channel.Red | Advanced | [ColorGrading.cs:226](../src/HS2PostProcessing/Modules/ColorGrading.cs#L226) |
| `MixerRedRed` / Red | FloatParam | scene | candidate / linear | 0 == 0 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerRedGreen` / Green | FloatParam | scene | candidate / linear | 0 == 1 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerRedBlue` / Blue | FloatParam | scene | candidate / linear | 0 == 2 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerGreenRed` / Red | FloatParam | scene | candidate / linear | 1 == 0 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerGreenGreen` / Green | FloatParam | scene | candidate / linear | 1 == 1 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerGreenBlue` / Blue | FloatParam | scene | candidate / linear | 1 == 2 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerBlueRed` / Red | FloatParam | scene | candidate / linear | 2 == 0 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerBlueGreen` / Green | FloatParam | scene | candidate / linear | 2 == 1 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `MixerBlueBlue` / Blue | FloatParam | scene | candidate / linear | 2 == 2 ? 100f : 0f; -200f … 200f | Advanced, Conditional | [ColorGrading.cs:234](../src/HS2PostProcessing/Modules/ColorGrading.cs#L234) |
| `ToeStrength` / Toe Strength | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [ColorGrading.cs:240](../src/HS2PostProcessing/Modules/ColorGrading.cs#L240) |
| `ToeLength` / Toe Length | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [ColorGrading.cs:241](../src/HS2PostProcessing/Modules/ColorGrading.cs#L241) |
| `ShoulderStrength` / Shoulder Strength | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [ColorGrading.cs:242](../src/HS2PostProcessing/Modules/ColorGrading.cs#L242) |
| `ShoulderLength` / Shoulder Length | FloatParam | scene | candidate / linear | 0.5f; 0f … 10f | Advanced, Conditional | [ColorGrading.cs:243](../src/HS2PostProcessing/Modules/ColorGrading.cs#L243) |
| `ShoulderAngle` / Shoulder Angle | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [ColorGrading.cs:244](../src/HS2PostProcessing/Modules/ColorGrading.cs#L244) |
| `CurveGamma` / Curve Gamma | FloatParam | scene | candidate / linear | 1f; 0.01f … 5f | Advanced, Conditional | [ColorGrading.cs:245](../src/HS2PostProcessing/Modules/ColorGrading.cs#L245) |
| `PreBrightness` / Brightness | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [ColorGrading.cs:249](../src/HS2PostProcessing/Modules/ColorGrading.cs#L249) |
| `PreContrast` / Contrast | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [ColorGrading.cs:250](../src/HS2PostProcessing/Modules/ColorGrading.cs#L250) |
| `PreSaturation` / Saturation | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [ColorGrading.cs:251](../src/HS2PostProcessing/Modules/ColorGrading.cs#L251) |
| `PostLift` / Lift | ColorParam | scene | candidate / color | Color.white | Advanced, Conditional | [ColorGrading.cs:252](../src/HS2PostProcessing/Modules/ColorGrading.cs#L252) |
| `PostLiftOffset` / Lift Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Advanced, Conditional | [ColorGrading.cs:253](../src/HS2PostProcessing/Modules/ColorGrading.cs#L253) |
| `PostGamma` / Gamma | ColorParam | scene | candidate / color | Color.white | Advanced, Conditional | [ColorGrading.cs:254](../src/HS2PostProcessing/Modules/ColorGrading.cs#L254) |
| `PostGammaOffset` / Gamma Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Advanced, Conditional | [ColorGrading.cs:255](../src/HS2PostProcessing/Modules/ColorGrading.cs#L255) |
| `PostGain` / Gain | ColorParam | scene | candidate / color | Color.white | Advanced, Conditional | [ColorGrading.cs:256](../src/HS2PostProcessing/Modules/ColorGrading.cs#L256) |
| `PostGainOffset` / Gain Level | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Advanced, Conditional | [ColorGrading.cs:257](../src/HS2PostProcessing/Modules/ColorGrading.cs#L257) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | true | Normal | [ColorGrading.cs:155](../src/HS2PostProcessing/Modules/ColorGrading.cs#L155) |

## Contact Shadows (`ContactShadows`) — 6

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `LightName` / Light | NameParam | scene | adapter / reference-step | — | Normal | [ContactShadows.cs:29](../src/HS2PostProcessing/Modules/ContactShadows.cs#L29) |
| `RejectionDepth` / Rejection Depth | FloatParam | scene | candidate / linear | 0.5f; 0f … 5f | Normal | [ContactShadows.cs:31](../src/HS2PostProcessing/Modules/ContactShadows.cs#L31) |
| `SampleCount` / Samples | FloatParam | scene | candidate / linear | 16f; 4f … 32f | Normal | [ContactShadows.cs:32](../src/HS2PostProcessing/Modules/ContactShadows.cs#L32) |
| `TemporalFilter` / Temporal Filter | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [ContactShadows.cs:33](../src/HS2PostProcessing/Modules/ContactShadows.cs#L33) |
| `Downsample` / Half Resolution | BoolParam | scene | candidate / step | false | Normal | [ContactShadows.cs:34](../src/HS2PostProcessing/Modules/ContactShadows.cs#L34) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ContactShadows.cs:28](../src/HS2PostProcessing/Modules/ContactShadows.cs#L28) |

## Deferred Decals (`DeferredDecals`) — 8

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `DistanceCulling` / Distance Fade | BoolParam | scene | candidate / step | true | Normal | [DeferredDecals.cs:28](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L28) |
| `StartFadeDistance` / Fade Start | FloatParam | scene | candidate / linear | 50f; 0f … 500f | Normal | [DeferredDecals.cs:29](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L29) |
| `FadeLength` / Fade Length | FloatParam | scene | candidate / linear | 2f; 0f … 50f | Normal | [DeferredDecals.cs:30](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L30) |
| `FrustumCulling` / Frustum Culling | BoolParam | scene | candidate / step | true | Advanced | [DeferredDecals.cs:31](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L31) |
| `UseExclusionMask` / Exclusion Mask | BoolParam | scene | candidate / step | false | Advanced | [DeferredDecals.cs:32](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L32) |
| `ExclusionMask` / Excluded Layers | MaskParam | scene | candidate / step | 0 | Advanced, Conditional | [DeferredDecals.cs:33](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L33) |
| `LockRebuild` / Lock Rebuild | BoolParam | scene | candidate / step | false | Advanced | [DeferredDecals.cs:34](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L34) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | true | Normal | [DeferredDecals.cs:27](../src/HS2PostProcessing/Modules/DeferredDecals.cs#L27) |

## Depth of Field (`DepthOfField`) — 19

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Engine` / Engine | ChoiceParam<Engine> | scene | candidate / step | Engine.Standard | Normal | [DepthOfField.cs:52](../src/HS2PostProcessing/Modules/DepthOfField.cs#L52) |
| `Focus` / Focus | ChoiceParam<Focus> | scene | candidate / step | Focus.Manual | Normal | [DepthOfField.cs:55](../src/HS2PostProcessing/Modules/DepthOfField.cs#L55) |
| `FocusDistance` / Distance | FloatParam | scene | candidate / linear | 10f; 0.1f … 100f | Conditional | [DepthOfField.cs:57](../src/HS2PostProcessing/Modules/DepthOfField.cs#L57) |
| `FocusSpeed` / Focus Speed | FloatParam | scene | candidate / linear | 6f; 1f … 12f | Conditional | [DepthOfField.cs:59](../src/HS2PostProcessing/Modules/DepthOfField.cs#L59) |
| `FocusPoint` / Screen Point | VectorParam | scene | candidate / vector | new Vector3(0.5f, 0.5f, 0f) | Conditional | [DepthOfField.cs:61](../src/HS2PostProcessing/Modules/DepthOfField.cs#L61) |
| `EaseFocus` / Ease Focus | BoolParam | scene | candidate / step | true | Conditional | [DepthOfField.cs:63](../src/HS2PostProcessing/Modules/DepthOfField.cs#L63) |
| `FocusTimeNear` / Time to Near | FloatParam | scene | candidate / linear | 0.05f; 0.001f … 1f | Advanced, Conditional | [DepthOfField.cs:65](../src/HS2PostProcessing/Modules/DepthOfField.cs#L65) |
| `FocusTimeFar` / Time to Far | FloatParam | scene | candidate / linear | 0.05f; 0.001f … 1f | Advanced, Conditional | [DepthOfField.cs:67](../src/HS2PostProcessing/Modules/DepthOfField.cs#L67) |
| `Aperture` / Aperture | FloatParam | scene | candidate / linear | 5.6f; 1f … 22f | Normal | [DepthOfField.cs:69](../src/HS2PostProcessing/Modules/DepthOfField.cs#L69) |
| `FocalLength` / Focal Length | FloatParam | scene | candidate / linear | 50f; 10f … 300f | Normal | [DepthOfField.cs:70](../src/HS2PostProcessing/Modules/DepthOfField.cs#L70) |
| `MaxBlur` / Max Blur | ChoiceParam<KernelSize> | scene | candidate / step | KernelSize.Medium | Normal | [DepthOfField.cs:71](../src/HS2PostProcessing/Modules/DepthOfField.cs#L71) |
| `Samples` / Samples | FloatParam | scene | candidate / linear | 400f; 16f … 2048f | Normal | [DepthOfField.cs:74](../src/HS2PostProcessing/Modules/DepthOfField.cs#L74) |
| `BokehBoost` / Bokeh Boost | FloatParam | scene | candidate / linear | 1f; 1f … 10f | Conditional | [DepthOfField.cs:76](../src/HS2PostProcessing/Modules/DepthOfField.cs#L76) |
| `Radius` / Blur Scale | FloatParam | scene | candidate / linear | 1f; 1f … 10f | Conditional | [DepthOfField.cs:78](../src/HS2PostProcessing/Modules/DepthOfField.cs#L78) |
| `BackgroundMultiplier` / Background | FloatParam | scene | candidate / linear | 1f; 1f … 2f | Advanced, Conditional | [DepthOfField.cs:79](../src/HS2PostProcessing/Modules/DepthOfField.cs#L79) |
| `StabilityFilter` / Stable Edges | BoolParam | scene | candidate / step | false | Advanced, Conditional | [DepthOfField.cs:81](../src/HS2PostProcessing/Modules/DepthOfField.cs#L81) |
| `HalfResolution` / Half Res | BoolParam | scene | candidate / step | false | Advanced, Conditional | [DepthOfField.cs:83](../src/HS2PostProcessing/Modules/DepthOfField.cs#L83) |
| `ShowFocus` / Show Focus | BoolParam | scene | candidate / step | false | Advanced, Conditional | [DepthOfField.cs:84](../src/HS2PostProcessing/Modules/DepthOfField.cs#L84) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [DepthOfField.cs:51](../src/HS2PostProcessing/Modules/DepthOfField.cs#L51) |

## Directional Lights (`DirectionalLights`) — 32

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Name` / Name | TextParam | object | exclude / custom-text | — | Conditional | [Lights.cs:267](../src/HS2PostProcessing/Modules/Lights.cs#L267) |
| `Color` / Color | ColorParam | object | candidate / color | Color.white | Normal | [Lights.cs:269](../src/HS2PostProcessing/Modules/Lights.cs#L269) |
| `Intensity` / Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:276](../src/HS2PostProcessing/Modules/Lights.cs#L276) |
| `Indirect` / Indirect Multiplier | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:277](../src/HS2PostProcessing/Modules/Lights.cs#L277) |
| `Sun` / Sun Source | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:280](../src/HS2PostProcessing/Modules/Lights.cs#L280) |
| `FollowCamera` / Follow Camera | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:286](../src/HS2PostProcessing/Modules/Lights.cs#L286) |
| `Pitch` / Vertical Rotation | FloatParam | object | candidate / linear | 0f; -90f … 90f | Conditional | [Lights.cs:287](../src/HS2PostProcessing/Modules/Lights.cs#L287) |
| `Yaw` / Horizontal Rotation | FloatParam | object | candidate / linear | 0f; -179.9f … 180f | Conditional | [Lights.cs:288](../src/HS2PostProcessing/Modules/Lights.cs#L288) |
| `Shadows` / Shadow Type | ChoiceParam<LightShadows> | object | candidate / step | LightShadows.Soft | Normal | [Lights.cs:297](../src/HS2PostProcessing/Modules/Lights.cs#L297) |
| `ShadowStrength` / Strength | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:300](../src/HS2PostProcessing/Modules/Lights.cs#L300) |
| `ShadowBias` / Bias | FloatParam | object | candidate / linear | 0.05f; 0f … 2f | Conditional | [Lights.cs:301](../src/HS2PostProcessing/Modules/Lights.cs#L301) |
| `ShadowNormalBias` / Normal Bias | FloatParam | object | candidate / linear | 0.4f; 0f … 3f | Conditional | [Lights.cs:302](../src/HS2PostProcessing/Modules/Lights.cs#L302) |
| `ShadowNearPlane` / Near Plane | FloatParam | object | candidate / linear | 0.2f; 0f … 10f | Conditional | [Lights.cs:303](../src/HS2PostProcessing/Modules/Lights.cs#L303) |
| `ShadowResolution` / Resolution | ChoiceParam<Resolution> | object | candidate / step | Resolution.Default | Conditional | [Lights.cs:304](../src/HS2PostProcessing/Modules/Lights.cs#L304) |
| `Volumetric` / Volumetric | BoolParam | object | candidate / step | false | Normal | [Lights.cs:313](../src/HS2PostProcessing/Modules/Lights.cs#L313) |
| `VolSamples` / Samples | FloatParam | object | candidate / linear | 16f; 1f … 32f | Conditional | [Lights.cs:315](../src/HS2PostProcessing/Modules/Lights.cs#L315) |
| `VolScattering` / Scattering | FloatParam | object | candidate / linear | 0.1f; 0f … 3f | Conditional | [Lights.cs:316](../src/HS2PostProcessing/Modules/Lights.cs#L316) |
| `VolExtinction` / Extinction | FloatParam | object | candidate / linear | 0f; 0f … 0.1f | Conditional | [Lights.cs:317](../src/HS2PostProcessing/Modules/Lights.cs#L317) |
| `VolMieG` / Anisotropy | FloatParam | object | candidate / linear | 0.1f; 0f … 0.999f | Conditional | [Lights.cs:318](../src/HS2PostProcessing/Modules/Lights.cs#L318) |
| `VolHeightFog` / Height Fog | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:319](../src/HS2PostProcessing/Modules/Lights.cs#L319) |
| `VolHeightScale` / Height Scale | FloatParam | object | candidate / linear | 0.1f; 0f … 0.5f | Conditional | [Lights.cs:320](../src/HS2PostProcessing/Modules/Lights.cs#L320) |
| `VolGroundLevel` / Ground Level | FloatParam | object | candidate / linear | 0f; -100f … 100f | Conditional | [Lights.cs:321](../src/HS2PostProcessing/Modules/Lights.cs#L321) |
| `VolNoise` / Noise | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:322](../src/HS2PostProcessing/Modules/Lights.cs#L322) |
| `VolNoiseScale` / Noise Scale | FloatParam | object | candidate / linear | 0.015f; 0f … 0.2f | Conditional | [Lights.cs:323](../src/HS2PostProcessing/Modules/Lights.cs#L323) |
| `VolNoiseIntensity` / Noise Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:324](../src/HS2PostProcessing/Modules/Lights.cs#L324) |
| `VolNoiseOffset` / Noise Offset | FloatParam | object | candidate / linear | 0.3f; 0f … 1f | Conditional | [Lights.cs:325](../src/HS2PostProcessing/Modules/Lights.cs#L325) |
| `VolNoiseVelocity` / Noise Velocity | VectorParam | object | candidate / vector | new Vector3(3f, 3f, 0f) | Conditional | [Lights.cs:326](../src/HS2PostProcessing/Modules/Lights.cs#L326) |
| `VolSkyExtinction` / Sky Extinction | FloatParam | object | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [Lights.cs:327](../src/HS2PostProcessing/Modules/Lights.cs#L327) |
| `VolRayLength` / Max Ray Length | FloatParam | object | candidate / linear | 400f; 0f … 1000f | Advanced, Conditional | [Lights.cs:328](../src/HS2PostProcessing/Modules/Lights.cs#L328) |
| `RenderMode` / Render Mode | ChoiceParam<LightRenderMode> | object | candidate / step | LightRenderMode.Auto | Advanced | [Lights.cs:330](../src/HS2PostProcessing/Modules/Lights.cs#L330) |
| `CullingMask` / Culling Mask | MaskParam | object | candidate / step | -1 | Advanced | [Lights.cs:333](../src/HS2PostProcessing/Modules/Lights.cs#L333) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## Edge Detection (`EdgeDetection`) — 9

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Algorithm` / Algorithm | ChoiceParam<Algorithm> | scene | candidate / step | Algorithm.Roberts | Normal | [Stylize.cs:188](../src/HS2PostProcessing/Modules/Stylize.cs#L188) |
| `Neon` / Neon | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:190](../src/HS2PostProcessing/Modules/Stylize.cs#L190) |
| `EdgeWidth` / Width | FloatParam | scene | candidate / linear | 0.3f; 0.05f … 5f | Normal | [Stylize.cs:191](../src/HS2PostProcessing/Modules/Stylize.cs#L191) |
| `EdgeColor` / Edge | ColorParam | scene | candidate / color | Color.black | Conditional | [Stylize.cs:192](../src/HS2PostProcessing/Modules/Stylize.cs#L192) |
| `Background` / Background | ColorParam | scene | candidate / color | Color.white | Conditional | [Stylize.cs:193](../src/HS2PostProcessing/Modules/Stylize.cs#L193) |
| `NeonBackground` / Background | ColorParam | scene | candidate / color | Color.black | Conditional | [Stylize.cs:194](../src/HS2PostProcessing/Modules/Stylize.cs#L194) |
| `Brightness` / Brightness | FloatParam | scene | candidate / linear | 1f; 0.2f … 2f | Conditional | [Stylize.cs:195](../src/HS2PostProcessing/Modules/Stylize.cs#L195) |
| `BackgroundFade` / Background | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Stylize.cs:196](../src/HS2PostProcessing/Modules/Stylize.cs#L196) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:187](../src/HS2PostProcessing/Modules/Stylize.cs#L187) |

## Environment Reflections (`EnvironmentReflections`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Source` / Source | ChoiceParam<DefaultReflectionMode> | scene | candidate / step | DefaultReflectionMode.Skybox | Normal | [Environment.cs:212](../src/HS2PostProcessing/Modules/Environment.cs#L212) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Environment.cs:215](../src/HS2PostProcessing/Modules/Environment.cs#L215) |
| `Bounces` / Bounces | FloatParam | scene | candidate / linear | 1f; 1f … 5f | Normal | [Environment.cs:216](../src/HS2PostProcessing/Modules/Environment.cs#L216) |
| `Resolution` / Resolution | ChoiceParam<Resolution> | scene | candidate / step | Resolution.R128 | Advanced | [Environment.cs:217](../src/HS2PostProcessing/Modules/Environment.cs#L217) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Environment.cs:211](../src/HS2PostProcessing/Modules/Environment.cs#L211) |

## Frost (`FrostFX`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Level` / Level | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [FrostFx.cs:37](../src/HS2PostProcessing/Modules/FrostFx.cs#L37) |
| `Opacity` / Opacity | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [FrostFx.cs:38](../src/HS2PostProcessing/Modules/FrostFx.cs#L38) |
| `Distortion` / Distortion | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Normal | [FrostFx.cs:39](../src/HS2PostProcessing/Modules/FrostFx.cs#L39) |
| `Texture` / Frost | FileParam | scene | adapter / asset-step | — | Normal | [FrostFx.cs:40](../src/HS2PostProcessing/Modules/FrostFx.cs#L40) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [FrostFx.cs:36](../src/HS2PostProcessing/Modules/FrostFx.cs#L36) |

## GTRO (`GTAO`) — 11

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [OcclusionEngines.cs:195](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L195) |
| `Radius` / Radius | FloatParam | scene | candidate / linear | 2.5f; 1f … 5f | Normal | [OcclusionEngines.cs:196](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L196) |
| `Power` / Power | FloatParam | scene | candidate / linear | 1f; 1f … 8f | Normal | [OcclusionEngines.cs:197](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L197) |
| `MultiBounce` / Multi Bounce | BoolParam | scene | candidate / step | true | Normal | [OcclusionEngines.cs:198](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L198) |
| `DirSampler` / Directions | FloatParam | scene | candidate / linear | 4f; 1f … 4f | Normal | [OcclusionEngines.cs:199](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L199) |
| `SliceSampler` / Steps | FloatParam | scene | candidate / linear | 8f; 1f … 8f | Normal | [OcclusionEngines.cs:200](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L200) |
| `Sharpeness` / Sharpness | FloatParam | scene | candidate / linear | 0.25f; 0f … 1f | Normal | [OcclusionEngines.cs:201](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L201) |
| `TemporalScale` / Temporal Scale | FloatParam | scene | candidate / linear | 1f; 1f … 5f | Normal | [OcclusionEngines.cs:202](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L202) |
| `TemporalResponse` / Temporal Response | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [OcclusionEngines.cs:203](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L203) |
| `Debug` / Debug | ChoiceParam<GroundTruthAmbientOcclusion.OutPass> | scene | candidate / step | GroundTruthAmbientOcclusion.OutPass.OFF | Advanced | [OcclusionEngines.cs:204](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L204) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [OcclusionEngines.cs:194](../src/HS2PostProcessing/Modules/OcclusionEngines.cs#L194) |

## Global Fog (`GlobalFog`) — 9

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Color` / Color | ColorParam | scene | candidate / color | new Color(0.5f, 0.5f, 0.5f) | Normal | [GlobalFog.cs:35](../src/HS2PostProcessing/Modules/GlobalFog.cs#L35) |
| `Mode` / Mode | ChoiceParam<Mode> | scene | candidate / step | Mode.ExponentialSquared | Normal | [GlobalFog.cs:36](../src/HS2PostProcessing/Modules/GlobalFog.cs#L36) |
| `Height` / Height | FloatParam | scene | candidate / linear | 25f; 1f … 100f | Normal | [GlobalFog.cs:38](../src/HS2PostProcessing/Modules/GlobalFog.cs#L38) |
| `HeightDensity` / Height Density | FloatParam | scene | candidate / linear | 1f; 0.001f … 10f | Normal | [GlobalFog.cs:39](../src/HS2PostProcessing/Modules/GlobalFog.cs#L39) |
| `DistanceFog` / Distance Fog | BoolParam | scene | candidate / step | false | Normal | [GlobalFog.cs:40](../src/HS2PostProcessing/Modules/GlobalFog.cs#L40) |
| `StartDistance` / Start Distance | FloatParam | scene | candidate / linear | 0f; 0f … 100f | Normal | [GlobalFog.cs:41](../src/HS2PostProcessing/Modules/GlobalFog.cs#L41) |
| `RadialDistance` / Radial Distance | BoolParam | scene | candidate / step | true | Normal | [GlobalFog.cs:42](../src/HS2PostProcessing/Modules/GlobalFog.cs#L42) |
| `ExcludeFarPixels` / Exclude Sky | BoolParam | scene | candidate / step | true | Advanced | [GlobalFog.cs:43](../src/HS2PostProcessing/Modules/GlobalFog.cs#L43) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [GlobalFog.cs:34](../src/HS2PostProcessing/Modules/GlobalFog.cs#L34) |

## Film Grain (`Grain`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Normal | [Lens.cs:136](../src/HS2PostProcessing/Modules/Lens.cs#L136) |
| `Size` / Size | FloatParam | scene | candidate / linear | 1f; 0.3f … 3f | Normal | [Lens.cs:137](../src/HS2PostProcessing/Modules/Lens.cs#L137) |
| `Luminance` / In Shadows | FloatParam | scene | candidate / linear | 0.8f; 0f … 1f | Normal | [Lens.cs:138](../src/HS2PostProcessing/Modules/Lens.cs#L138) |
| `Colored` / Colored | BoolParam | scene | candidate / step | true | Normal | [Lens.cs:139](../src/HS2PostProcessing/Modules/Lens.cs#L139) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Lens.cs:135](../src/HS2PostProcessing/Modules/Lens.cs#L135) |

## Image Block (`ImageBlock`) — 16

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Style` / Style | ChoiceParam<Style> | scene | candidate / step | Style.V1 | Normal | [Glitch.cs:141](../src/HS2PostProcessing/Modules/Glitch.cs#L141) |
| `Speed` / Speed | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Glitch.cs:144](../src/HS2PostProcessing/Modules/Glitch.cs#L144) |
| `BlockSize` / Block Size | FloatParam | scene | candidate / linear | 8f; 0f … 50f | Conditional | [Glitch.cs:145](../src/HS2PostProcessing/Modules/Glitch.cs#L145) |
| `MaxSplitX` / Split X | FloatParam | scene | candidate / linear | 1f; 0f … 25f | Conditional | [Glitch.cs:146](../src/HS2PostProcessing/Modules/Glitch.cs#L146) |
| `MaxSplitY` / Split Y | FloatParam | scene | candidate / linear | 1f; 0f … 25f | Conditional | [Glitch.cs:147](../src/HS2PostProcessing/Modules/Glitch.cs#L147) |
| `Fade` / Fade | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Glitch.cs:148](../src/HS2PostProcessing/Modules/Glitch.cs#L148) |
| `Amount` / Amount | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Glitch.cs:149](../src/HS2PostProcessing/Modules/Glitch.cs#L149) |
| `RGBSplitIntensity` / RGB Split | FloatParam | scene | candidate / linear | 0.5f; 0f … 5f | Conditional | [Glitch.cs:150](../src/HS2PostProcessing/Modules/Glitch.cs#L150) |
| `Layer1U` / Layer 1 U | FloatParam | scene | candidate / linear | 9f; 0f … 50f | Advanced, Conditional | [Glitch.cs:151](../src/HS2PostProcessing/Modules/Glitch.cs#L151) |
| `Layer1V` / Layer 1 V | FloatParam | scene | candidate / linear | 9f; 0f … 50f | Advanced, Conditional | [Glitch.cs:152](../src/HS2PostProcessing/Modules/Glitch.cs#L152) |
| `Layer1Intensity` / Layer 1 Str. | FloatParam | scene | candidate / linear | 8f; 0f … 50f | Advanced, Conditional | [Glitch.cs:153](../src/HS2PostProcessing/Modules/Glitch.cs#L153) |
| `Layer2U` / Layer 2 U | FloatParam | scene | candidate / linear | 5f; 0f … 50f | Advanced, Conditional | [Glitch.cs:154](../src/HS2PostProcessing/Modules/Glitch.cs#L154) |
| `Layer2V` / Layer 2 V | FloatParam | scene | candidate / linear | 5f; 0f … 50f | Advanced, Conditional | [Glitch.cs:155](../src/HS2PostProcessing/Modules/Glitch.cs#L155) |
| `Layer2Intensity` / Layer 2 Str. | FloatParam | scene | candidate / linear | 4f; 0f … 50f | Advanced, Conditional | [Glitch.cs:156](../src/HS2PostProcessing/Modules/Glitch.cs#L156) |
| `Debug` / Show Blocks | BoolParam | scene | candidate / step | false | Advanced | [Glitch.cs:157](../src/HS2PostProcessing/Modules/Glitch.cs#L157) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Glitch.cs:140](../src/HS2PostProcessing/Modules/Glitch.cs#L140) |

## Lens Distortion (`LensDistortion`) — 7

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 20f; -100f … 100f | Normal | [Lens.cs:102](../src/HS2PostProcessing/Modules/Lens.cs#L102) |
| `Scale` / Scale | FloatParam | scene | candidate / linear | 1f; 0.01f … 5f | Normal | [Lens.cs:103](../src/HS2PostProcessing/Modules/Lens.cs#L103) |
| `IntensityX` / Horizontal | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced | [Lens.cs:104](../src/HS2PostProcessing/Modules/Lens.cs#L104) |
| `IntensityY` / Vertical | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced | [Lens.cs:105](../src/HS2PostProcessing/Modules/Lens.cs#L105) |
| `CenterX` / Center X | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Advanced | [Lens.cs:106](../src/HS2PostProcessing/Modules/Lens.cs#L106) |
| `CenterY` / Center Y | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Advanced | [Lens.cs:107](../src/HS2PostProcessing/Modules/Lens.cs#L107) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Lens.cs:101](../src/HS2PostProcessing/Modules/Lens.cs#L101) |

## Light Leaks (`LightLeaks`) — 7

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Normal | [Stylize.cs:295](../src/HS2PostProcessing/Modules/Stylize.cs#L295) |
| `MoveSpeed` / Speed | FloatParam | scene | candidate / linear | 1.5f; 0f … 4f | Normal | [Stylize.cs:296](../src/HS2PostProcessing/Modules/Stylize.cs#L296) |
| `Red` / Red | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Stylize.cs:297](../src/HS2PostProcessing/Modules/Stylize.cs#L297) |
| `Yellow` / Yellow | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Stylize.cs:298](../src/HS2PostProcessing/Modules/Stylize.cs#L298) |
| `Blue` / Blue | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Stylize.cs:299](../src/HS2PostProcessing/Modules/Stylize.cs#L299) |
| `ScreenBlend` / Screen Blend | BoolParam | scene | candidate / step | false | Advanced | [Stylize.cs:300](../src/HS2PostProcessing/Modules/Stylize.cs#L300) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:294](../src/HS2PostProcessing/Modules/Stylize.cs#L294) |

## Motion Blur (`MotionBlur`) — 3

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `ShutterAngle` / Shutter Angle | FloatParam | scene | candidate / linear | 180f; 0f … 360f | Normal | [Lens.cs:165](../src/HS2PostProcessing/Modules/Lens.cs#L165) |
| `SampleCount` / Samples | FloatParam | scene | candidate / linear | 10f; 4f … 32f | Normal | [Lens.cs:166](../src/HS2PostProcessing/Modules/Lens.cs#L166) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Lens.cs:164](../src/HS2PostProcessing/Modules/Lens.cs#L164) |

## Next-Gen Soft Shadows (`NGSS`) — 19

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Samples` / Samples | FloatParam | scene | candidate / linear | 24f; 4f … 32f | Normal | [Ngss.cs:39](../src/HS2PostProcessing/Modules/Ngss.cs#L39) |
| `Filter` / Filter Samples | FloatParam | scene | candidate / linear | 128f; 8f … 128f | Normal | [Ngss.cs:40](../src/HS2PostProcessing/Modules/Ngss.cs#L40) |
| `SamplingDistance` / Sampling Distance | FloatParam | scene | candidate / linear | 120f; 0f … 500f | Normal | [Ngss.cs:41](../src/HS2PostProcessing/Modules/Ngss.cs#L41) |
| `Softness` / Softness | FloatParam | scene | candidate / linear | 1f; 0f … 3f | Normal | [Ngss.cs:42](../src/HS2PostProcessing/Modules/Ngss.cs#L42) |
| `Opacity` / Opacity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Ngss.cs:43](../src/HS2PostProcessing/Modules/Ngss.cs#L43) |
| `PCSS` / Contact Hardening | BoolParam | scene | candidate / step | true | Normal | [Ngss.cs:44](../src/HS2PostProcessing/Modules/Ngss.cs#L44) |
| `PcssNear` / Softness Near | FloatParam | scene | candidate / linear | 0.125f; 0f … 2f | Conditional | [Ngss.cs:45](../src/HS2PostProcessing/Modules/Ngss.cs#L45) |
| `PcssFar` / Softness Far | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Ngss.cs:46](../src/HS2PostProcessing/Modules/Ngss.cs#L46) |
| `Denoiser` / Denoiser | BoolParam | scene | candidate / step | false | Normal | [Ngss.cs:47](../src/HS2PostProcessing/Modules/Ngss.cs#L47) |
| `DenoiserIterations` / Iterations | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Conditional | [Ngss.cs:48](../src/HS2PostProcessing/Modules/Ngss.cs#L48) |
| `DenoiserBlur` / Blur | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Ngss.cs:49](../src/HS2PostProcessing/Modules/Ngss.cs#L49) |
| `DenoiserEdge` / Edge Tolerance | FloatParam | scene | candidate / linear | 1f; 0.05f … 1f | Conditional | [Ngss.cs:50](../src/HS2PostProcessing/Modules/Ngss.cs#L50) |
| `CascadeBlending` / Cascade Blending | BoolParam | scene | candidate / step | true | Normal | [Ngss.cs:51](../src/HS2PostProcessing/Modules/Ngss.cs#L51) |
| `CascadeBlend` / Blend | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Ngss.cs:52](../src/HS2PostProcessing/Modules/Ngss.cs#L52) |
| `CascadeNormalization` / Match Softness | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Ngss.cs:53](../src/HS2PostProcessing/Modules/Ngss.cs#L53) |
| `Dithering` / Dithering | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced | [Ngss.cs:54](../src/HS2PostProcessing/Modules/Ngss.cs#L54) |
| `ReceiverPlaneBias` / Receiver Plane Bias | BoolParam | scene | candidate / step | false | Advanced | [Ngss.cs:55](../src/HS2PostProcessing/Modules/Ngss.cs#L55) |
| `ForceHard` / Hard Local Shadows | BoolParam | scene | candidate / step | false | Advanced | [Ngss.cs:56](../src/HS2PostProcessing/Modules/Ngss.cs#L56) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Ngss.cs:38](../src/HS2PostProcessing/Modules/Ngss.cs#L38) |

## Perceptual Grading (`Oklab`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Lightness` / Lightness | FloatParam | scene | candidate / linear | 1f; 0.5f … 1.5f | Normal | [ColorExtras.cs:40](../src/HS2PostProcessing/Modules/ColorExtras.cs#L40) |
| `Chroma` / Chroma | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [ColorExtras.cs:41](../src/HS2PostProcessing/Modules/ColorExtras.cs#L41) |
| `Contrast` / Contrast | FloatParam | scene | candidate / linear | 1f; 0.5f … 2f | Normal | [ColorExtras.cs:42](../src/HS2PostProcessing/Modules/ColorExtras.cs#L42) |
| `HueShift` / Hue Shift | FloatParam | scene | candidate / linear | 0f; -180f … 180f | Normal | [ColorExtras.cs:43](../src/HS2PostProcessing/Modules/ColorExtras.cs#L43) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ColorExtras.cs:39](../src/HS2PostProcessing/Modules/ColorExtras.cs#L39) |

## Pixelize (`Pixelize`) — 9

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Shape` / Shape | ChoiceParam<Shape> | scene | candidate / step | Shape.Square | Normal | [Stylize.cs:87](../src/HS2PostProcessing/Modules/Stylize.cs#L87) |
| `PixelSize` / Size | FloatParam | scene | candidate / linear | 0.5f; 0.01f … 1f | Normal | [Stylize.cs:88](../src/HS2PostProcessing/Modules/Stylize.cs#L88) |
| `LedRadius` / LED Radius | FloatParam | scene | candidate / linear | 1f; 0.01f … 1f | Conditional | [Stylize.cs:89](../src/HS2PostProcessing/Modules/Stylize.cs#L89) |
| `Background` / Background | ColorParam | scene | candidate / color | Color.black | Conditional | [Stylize.cs:90](../src/HS2PostProcessing/Modules/Stylize.cs#L90) |
| `AutoRatio` / Square Pixels | BoolParam | scene | candidate / step | true | Normal | [Stylize.cs:91](../src/HS2PostProcessing/Modules/Stylize.cs#L91) |
| `PixelRatio` / Ratio | FloatParam | scene | candidate / linear | 1f; 0.2f … 5f | Conditional | [Stylize.cs:92](../src/HS2PostProcessing/Modules/Stylize.cs#L92) |
| `ScaleX` / Scale X | FloatParam | scene | candidate / linear | 1f; 0.2f … 5f | Advanced | [Stylize.cs:93](../src/HS2PostProcessing/Modules/Stylize.cs#L93) |
| `ScaleY` / Scale Y | FloatParam | scene | candidate / linear | 1f; 0.2f … 5f | Advanced | [Stylize.cs:94](../src/HS2PostProcessing/Modules/Stylize.cs#L94) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:86](../src/HS2PostProcessing/Modules/Stylize.cs#L86) |

## Planar Reflection (`PlanarReflection`) — 32

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Plane` / Plane | TextParam | scene | adapter / custom-text | — | Normal | [PlanarReflection.cs:47](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L47) |
| `SecondPlane` / Second Plane | BoolParam | scene | candidate / step | false | Normal | [PlanarReflection.cs:49](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L49) |
| `SecondPath` / Plane | TextParam | scene | adapter / custom-text | — | Conditional | [PlanarReflection.cs:50](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L50) |
| `SecondDownsample` / Downsample | FloatParam | scene | candidate / linear | 2f; 1f … 4f | Conditional | [PlanarReflection.cs:51](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L51) |
| `SecondSuperSampling` / Super Sampling | FloatParam | scene | candidate / linear | 1f; 1f … 2f | Conditional | [PlanarReflection.cs:52](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L52) |
| `SecondIntensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [PlanarReflection.cs:53](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L53) |
| `RefreshMode` / Refresh | ChoiceParam<Mode> | scene | candidate / step | Mode.EveryFrame | Normal | [PlanarReflection.cs:55](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L55) |
| `RenderInterval` / Every (s) | FloatParam | scene | candidate / linear | 1f; 0.05f … 10f | Conditional | [PlanarReflection.cs:57](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L57) |
| `ReflectionCamera` / Camera Path | ChoiceParam<Path> | scene | candidate / step | Path.Deferred | Normal | [PlanarReflection.cs:58](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L58) |
| `Downsample` / Downsample | FloatParam | scene | candidate / linear | 2f; 1f … 4f | Normal | [PlanarReflection.cs:60](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L60) |
| `SuperSampling` / Super Sampling | FloatParam | scene | candidate / linear | 1f; 1f … 2f | Normal | [PlanarReflection.cs:61](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L61) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Normal | [PlanarReflection.cs:62](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L62) |
| `NearClip` / Near Clip | FloatParam | scene | candidate / linear | 0.3f; 0.01f … 10f | Normal | [PlanarReflection.cs:64](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L64) |
| `FarClip` / Far Clip | FloatParam | scene | candidate / linear | 500f; 1f … 5000f | Normal | [PlanarReflection.cs:65](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L65) |
| `ObliqueClip` / Exact Clip | BoolParam | scene | candidate / step | false | Normal | [PlanarReflection.cs:66](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L66) |
| `ObliqueClipOffset` / Clip Offset | FloatParam | scene | candidate / linear | 0.01f; -0.2f … 0.2f | Conditional | [PlanarReflection.cs:68](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L68) |
| `ClipBias` / Clip Bias | FloatParam | scene | candidate / linear | 0f; -3f … 3f | Conditional | [PlanarReflection.cs:71](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L71) |
| `DoFInReflection` / Depth of Field | BoolParam | scene | candidate / step | false | Normal | [PlanarReflection.cs:74](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L74) |
| `Background` / Background | ColorParam | scene | candidate / color | Color.black | Advanced | [PlanarReflection.cs:76](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L76) |
| `SurfaceBlend` / Surface Blend | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [PlanarReflection.cs:78](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L78) |
| `NormalBoost` / Normal Distortion | FloatParam | scene | candidate / linear | 1f; 1f … 20f | Normal | [PlanarReflection.cs:80](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L80) |
| `UseJFA` / Fill Edges | BoolParam | scene | candidate / step | true | Normal | [PlanarReflection.cs:81](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L81) |
| `MinMipLevel` / Min Blur | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced | [PlanarReflection.cs:82](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L82) |
| `MipBias` / Blur Bias | FloatParam | scene | candidate / linear | 2f; 0f … 2f | Advanced | [PlanarReflection.cs:83](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L83) |
| `MipScale` / Blur Scale | FloatParam | scene | candidate / linear | 0.1f; 0.1f … 2f | Advanced | [PlanarReflection.cs:84](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L84) |
| `BlurSampleCount` / Blur Samples | FloatParam | scene | candidate / linear | 4f; 1f … 8f | Advanced | [PlanarReflection.cs:85](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L85) |
| `BlurRadius` / Blur Radius | FloatParam | scene | candidate / linear | 0.1f; 0f … 0.55f | Advanced | [PlanarReflection.cs:86](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L86) |
| `UseMSAA` / MSAA | BoolParam | scene | candidate / step | true | Advanced, Conditional | [PlanarReflection.cs:87](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L87) |
| `ReplaceItemMirrors` / Replace Item Mirror | BoolParam | scene | candidate / step | false | Advanced | [PlanarReflection.cs:88](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L88) |
| `Debug` / Debug | ChoiceParam<DebugMode> | scene | candidate / step | DebugMode.Off | Advanced | [PlanarReflection.cs:91](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L91) |
| `CompositeDebugView` / Composite View | FloatParam | scene | candidate / linear | 0f; 0f … 6f | Advanced | [PlanarReflection.cs:93](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L93) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [PlanarReflection.cs:46](../src/HS2PostProcessing/Modules/PlanarReflection.cs#L46) |

## Point Lights (`PointLights`) — 30

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Name` / Name | TextParam | object | exclude / custom-text | — | Conditional | [Lights.cs:267](../src/HS2PostProcessing/Modules/Lights.cs#L267) |
| `Color` / Color | ColorParam | object | candidate / color | Color.white | Normal | [Lights.cs:269](../src/HS2PostProcessing/Modules/Lights.cs#L269) |
| `Intensity` / Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:276](../src/HS2PostProcessing/Modules/Lights.cs#L276) |
| `Indirect` / Indirect Multiplier | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:277](../src/HS2PostProcessing/Modules/Lights.cs#L277) |
| `Range` / Range | FloatParam | object | candidate / linear | 10f; 0.1f … 500f | Conditional | [Lights.cs:292](../src/HS2PostProcessing/Modules/Lights.cs#L292) |
| `Shadows` / Shadow Type | ChoiceParam<LightShadows> | object | candidate / step | LightShadows.Soft | Normal | [Lights.cs:297](../src/HS2PostProcessing/Modules/Lights.cs#L297) |
| `ShadowStrength` / Strength | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:300](../src/HS2PostProcessing/Modules/Lights.cs#L300) |
| `ShadowBias` / Bias | FloatParam | object | candidate / linear | 0.05f; 0f … 2f | Conditional | [Lights.cs:301](../src/HS2PostProcessing/Modules/Lights.cs#L301) |
| `ShadowNormalBias` / Normal Bias | FloatParam | object | candidate / linear | 0.4f; 0f … 3f | Conditional | [Lights.cs:302](../src/HS2PostProcessing/Modules/Lights.cs#L302) |
| `ShadowNearPlane` / Near Plane | FloatParam | object | candidate / linear | 0.2f; 0f … 10f | Conditional | [Lights.cs:303](../src/HS2PostProcessing/Modules/Lights.cs#L303) |
| `ShadowResolution` / Resolution | ChoiceParam<Resolution> | object | candidate / step | Resolution.Default | Conditional | [Lights.cs:304](../src/HS2PostProcessing/Modules/Lights.cs#L304) |
| `Cookie` / Cookie | FileParam | object | adapter / asset-step | — | Conditional | [Lights.cs:308](../src/HS2PostProcessing/Modules/Lights.cs#L308) |
| `Volumetric` / Volumetric | BoolParam | object | candidate / step | false | Normal | [Lights.cs:313](../src/HS2PostProcessing/Modules/Lights.cs#L313) |
| `VolSamples` / Samples | FloatParam | object | candidate / linear | 16f; 1f … 32f | Conditional | [Lights.cs:315](../src/HS2PostProcessing/Modules/Lights.cs#L315) |
| `VolScattering` / Scattering | FloatParam | object | candidate / linear | 0.1f; 0f … 3f | Conditional | [Lights.cs:316](../src/HS2PostProcessing/Modules/Lights.cs#L316) |
| `VolExtinction` / Extinction | FloatParam | object | candidate / linear | 0f; 0f … 0.1f | Conditional | [Lights.cs:317](../src/HS2PostProcessing/Modules/Lights.cs#L317) |
| `VolMieG` / Anisotropy | FloatParam | object | candidate / linear | 0.1f; 0f … 0.999f | Conditional | [Lights.cs:318](../src/HS2PostProcessing/Modules/Lights.cs#L318) |
| `VolHeightFog` / Height Fog | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:319](../src/HS2PostProcessing/Modules/Lights.cs#L319) |
| `VolHeightScale` / Height Scale | FloatParam | object | candidate / linear | 0.1f; 0f … 0.5f | Conditional | [Lights.cs:320](../src/HS2PostProcessing/Modules/Lights.cs#L320) |
| `VolGroundLevel` / Ground Level | FloatParam | object | candidate / linear | 0f; -100f … 100f | Conditional | [Lights.cs:321](../src/HS2PostProcessing/Modules/Lights.cs#L321) |
| `VolNoise` / Noise | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:322](../src/HS2PostProcessing/Modules/Lights.cs#L322) |
| `VolNoiseScale` / Noise Scale | FloatParam | object | candidate / linear | 0.015f; 0f … 0.2f | Conditional | [Lights.cs:323](../src/HS2PostProcessing/Modules/Lights.cs#L323) |
| `VolNoiseIntensity` / Noise Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:324](../src/HS2PostProcessing/Modules/Lights.cs#L324) |
| `VolNoiseOffset` / Noise Offset | FloatParam | object | candidate / linear | 0.3f; 0f … 1f | Conditional | [Lights.cs:325](../src/HS2PostProcessing/Modules/Lights.cs#L325) |
| `VolNoiseVelocity` / Noise Velocity | VectorParam | object | candidate / vector | new Vector3(3f, 3f, 0f) | Conditional | [Lights.cs:326](../src/HS2PostProcessing/Modules/Lights.cs#L326) |
| `VolSkyExtinction` / Sky Extinction | FloatParam | object | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [Lights.cs:327](../src/HS2PostProcessing/Modules/Lights.cs#L327) |
| `VolRayLength` / Max Ray Length | FloatParam | object | candidate / linear | 400f; 0f … 1000f | Advanced, Conditional | [Lights.cs:328](../src/HS2PostProcessing/Modules/Lights.cs#L328) |
| `RenderMode` / Render Mode | ChoiceParam<LightRenderMode> | object | candidate / step | LightRenderMode.Auto | Advanced | [Lights.cs:330](../src/HS2PostProcessing/Modules/Lights.cs#L330) |
| `CullingMask` / Culling Mask | MaskParam | object | candidate / step | -1 | Advanced | [Lights.cs:333](../src/HS2PostProcessing/Modules/Lights.cs#L333) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## RGB Split (`RGBSplit`) — 15

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Style` / Style | ChoiceParam<Style> | scene | candidate / step | Style.V1 | Normal | [Glitch.cs:52](../src/HS2PostProcessing/Modules/Glitch.cs#L52) |
| `Direction` / Direction | ChoiceParam<Direction> | scene | candidate / step | Direction.Horizontal | Conditional | [Glitch.cs:55](../src/HS2PostProcessing/Modules/Glitch.cs#L55) |
| `Amount` / Amount | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Glitch.cs:57](../src/HS2PostProcessing/Modules/Glitch.cs#L57) |
| `Amount3` / Amount | FloatParam | scene | candidate / linear | 1f; 0f … 200f | Conditional | [Glitch.cs:58](../src/HS2PostProcessing/Modules/Glitch.cs#L58) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.5f; 0f … 5f | Conditional | [Glitch.cs:59](../src/HS2PostProcessing/Modules/Glitch.cs#L59) |
| `Amplitude` / Amplitude | FloatParam | scene | candidate / linear | 3f; 0f … 6f | Conditional | [Glitch.cs:60](../src/HS2PostProcessing/Modules/Glitch.cs#L60) |
| `Speed` / Speed | FloatParam | scene | candidate / linear | 1f; 0f … 15f | Conditional | [Glitch.cs:61](../src/HS2PostProcessing/Modules/Glitch.cs#L61) |
| `SlowSpeed` / Speed | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Glitch.cs:62](../src/HS2PostProcessing/Modules/Glitch.cs#L62) |
| `Fading` / Fading | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Glitch.cs:63](../src/HS2PostProcessing/Modules/Glitch.cs#L63) |
| `CenterFading` / Center Fade | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Glitch.cs:64](../src/HS2PostProcessing/Modules/Glitch.cs#L64) |
| `AmountR` / Red | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Advanced, Conditional | [Glitch.cs:65](../src/HS2PostProcessing/Modules/Glitch.cs#L65) |
| `AmountB` / Blue | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Advanced, Conditional | [Glitch.cs:66](../src/HS2PostProcessing/Modules/Glitch.cs#L66) |
| `Interval` / Interval | ChoiceParam<Interval> | scene | candidate / step | Interval.Random | Conditional | [Glitch.cs:67](../src/HS2PostProcessing/Modules/Glitch.cs#L67) |
| `Frequency` / Frequency | FloatParam | scene | candidate / linear | 3f; 0.1f … 25f | Conditional | [Glitch.cs:69](../src/HS2PostProcessing/Modules/Glitch.cs#L69) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Glitch.cs:51](../src/HS2PostProcessing/Modules/Glitch.cs#L51) |

## Radiant GI (`RadiantGI`) — 51

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `IndirectIntensity` / GI Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 8f | Normal | [RadiantGi.cs:48](../src/HS2PostProcessing/Modules/RadiantGi.cs#L48) |
| `SourceBrightness` / Source Brightness | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [RadiantGi.cs:49](../src/HS2PostProcessing/Modules/RadiantGi.cs#L49) |
| `GIWeight` / GI Weight | FloatParam | scene | candidate / linear | 0f; 0f … 4f | Normal | [RadiantGi.cs:50](../src/HS2PostProcessing/Modules/RadiantGi.cs#L50) |
| `BrightnessThreshold` / Brightness Threshold | FloatParam | scene | candidate / linear | 0f; 0f … 16f | Advanced | [RadiantGi.cs:51](../src/HS2PostProcessing/Modules/RadiantGi.cs#L51) |
| `BrightnessMax` / Brightness Max | FloatParam | scene | candidate / linear | 8f; 0f … 32f | Advanced | [RadiantGi.cs:52](../src/HS2PostProcessing/Modules/RadiantGi.cs#L52) |
| `IndirectMaxSourceBrightness` / Max Source Brightness | FloatParam | scene | candidate / linear | 8f; 0f … 32f | Advanced | [RadiantGi.cs:53](../src/HS2PostProcessing/Modules/RadiantGi.cs#L53) |
| `IndirectDistanceAttenuation` / Distance Attenuation | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [RadiantGi.cs:54](../src/HS2PostProcessing/Modules/RadiantGi.cs#L54) |
| `Saturation` / Saturation | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [RadiantGi.cs:55](../src/HS2PostProcessing/Modules/RadiantGi.cs#L55) |
| `SpecularContribution` / Specular | FloatParam | scene | candidate / linear | 0.25f; 0f … 1f | Normal | [RadiantGi.cs:56](../src/HS2PostProcessing/Modules/RadiantGi.cs#L56) |
| `NormalMapInfluence` / Normal Maps | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced | [RadiantGi.cs:57](../src/HS2PostProcessing/Modules/RadiantGi.cs#L57) |
| `RayCount` / Ray Count | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Normal | [RadiantGi.cs:59](../src/HS2PostProcessing/Modules/RadiantGi.cs#L59) |
| `RayMaxLength` / Max Length | FloatParam | scene | candidate / linear | 8f; 0.1f … 32f | Normal | [RadiantGi.cs:60](../src/HS2PostProcessing/Modules/RadiantGi.cs#L60) |
| `RayMaxSamples` / Max Samples | FloatParam | scene | candidate / linear | 32f; 2f … 128f | Normal | [RadiantGi.cs:61](../src/HS2PostProcessing/Modules/RadiantGi.cs#L61) |
| `RaytracerAccuracy` / Accuracy | FloatParam | scene | candidate / linear | 6f; 1f … 8f | Normal | [RadiantGi.cs:62](../src/HS2PostProcessing/Modules/RadiantGi.cs#L62) |
| `Thickness` / Thickness | FloatParam | scene | candidate / linear | 1f; 0.1f … 8f | Normal | [RadiantGi.cs:63](../src/HS2PostProcessing/Modules/RadiantGi.cs#L63) |
| `RayJitter` / Jitter | FloatParam | scene | candidate / linear | 0.4f; 0f … 2f | Normal | [RadiantGi.cs:64](../src/HS2PostProcessing/Modules/RadiantGi.cs#L64) |
| `Downsampling` / Downsampling | FloatParam | scene | candidate / linear | 3f; 1f … 4f | Normal | [RadiantGi.cs:65](../src/HS2PostProcessing/Modules/RadiantGi.cs#L65) |
| `RayBinarySearch` / Binary Search | BoolParam | scene | candidate / step | true | Advanced | [RadiantGi.cs:66](../src/HS2PostProcessing/Modules/RadiantGi.cs#L66) |
| `RayBounce` / Bounce | BoolParam | scene | candidate / step | false | Normal | [RadiantGi.cs:67](../src/HS2PostProcessing/Modules/RadiantGi.cs#L67) |
| `TemporalReprojection` / Temporal | BoolParam | scene | candidate / step | true | Normal | [RadiantGi.cs:69](../src/HS2PostProcessing/Modules/RadiantGi.cs#L69) |
| `TemporalResponseSpeed` / Response | FloatParam | scene | candidate / linear | 0f; 0f … 64f | Conditional | [RadiantGi.cs:70](../src/HS2PostProcessing/Modules/RadiantGi.cs#L70) |
| `TemporalDepthRejection` / Depth Rejection | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Advanced, Conditional | [RadiantGi.cs:71](../src/HS2PostProcessing/Modules/RadiantGi.cs#L71) |
| `TemporalChromaThreshold` / Chroma Threshold | FloatParam | scene | candidate / linear | 0.2f; 0f … 2f | Advanced, Conditional | [RadiantGi.cs:72](../src/HS2PostProcessing/Modules/RadiantGi.cs#L72) |
| `FallbackReuseRays` / Reuse Rays | BoolParam | scene | candidate / step | false | Normal | [RadiantGi.cs:73](../src/HS2PostProcessing/Modules/RadiantGi.cs#L73) |
| `RayReuse` / Ray Reuse | FloatParam | scene | candidate / linear | 0.35f; 0f … 1f | Normal | [RadiantGi.cs:74](../src/HS2PostProcessing/Modules/RadiantGi.cs#L74) |
| `Smoothing` / Smoothing | FloatParam | scene | candidate / linear | 3f; 0f … 4f | Normal | [RadiantGi.cs:75](../src/HS2PostProcessing/Modules/RadiantGi.cs#L75) |
| `NearCameraAttenuation` / Near Camera Fade | FloatParam | scene | candidate / linear | 0f; 0f … 8f | Advanced | [RadiantGi.cs:77](../src/HS2PostProcessing/Modules/RadiantGi.cs#L77) |
| `NearFieldObscurance` / Obscurance | FloatParam | scene | candidate / linear | 0f; 0f … 4f | Advanced | [RadiantGi.cs:78](../src/HS2PostProcessing/Modules/RadiantGi.cs#L78) |
| `NearFieldObscuranceSpread` / Spread | FloatParam | scene | candidate / linear | 0.2f; 0.01f … 1f | Advanced, Conditional | [RadiantGi.cs:79](../src/HS2PostProcessing/Modules/RadiantGi.cs#L79) |
| `NearFieldObscuranceOccluderDistance` / Occluder Distance | FloatParam | scene | candidate / linear | 0.825f; 0f … 1f | Advanced, Conditional | [RadiantGi.cs:80](../src/HS2PostProcessing/Modules/RadiantGi.cs#L80) |
| `NearFieldObscuranceMaxCameraDistance` / Max Distance | FloatParam | scene | candidate / linear | 125f; 0f … 300f | Advanced, Conditional | [RadiantGi.cs:81](../src/HS2PostProcessing/Modules/RadiantGi.cs#L81) |
| `NearFieldObscuranceTintColor` / Tint | ColorParam | scene | candidate / color | Color.black | Advanced, Conditional | [RadiantGi.cs:82](../src/HS2PostProcessing/Modules/RadiantGi.cs#L82) |
| `OrganicLight` / Organic Light | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Advanced | [RadiantGi.cs:84](../src/HS2PostProcessing/Modules/RadiantGi.cs#L84) |
| `OrganicLightThreshold` / Threshold | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [RadiantGi.cs:86](../src/HS2PostProcessing/Modules/RadiantGi.cs#L86) |
| `OrganicLightSpread` / Spread | FloatParam | scene | candidate / linear | 0.98f; 0.9f … 1f | Advanced, Conditional | [RadiantGi.cs:87](../src/HS2PostProcessing/Modules/RadiantGi.cs#L87) |
| `OrganicLightNormalsInfluence` / Normal Influence | FloatParam | scene | candidate / linear | 0.95f; 0f … 1f | Advanced, Conditional | [RadiantGi.cs:88](../src/HS2PostProcessing/Modules/RadiantGi.cs#L88) |
| `OrganicLightTintColor` / Tint | ColorParam | scene | candidate / color | Color.white | Advanced, Conditional | [RadiantGi.cs:89](../src/HS2PostProcessing/Modules/RadiantGi.cs#L89) |
| `OrganicLightAnimationSpeed` / Animation | VectorParam | scene | candidate / vector | Vector3.zero | Advanced, Conditional | [RadiantGi.cs:90](../src/HS2PostProcessing/Modules/RadiantGi.cs#L90) |
| `OrganicLightDistanceScaling` / Distance Scaling | BoolParam | scene | candidate / step | false | Advanced, Conditional | [RadiantGi.cs:91](../src/HS2PostProcessing/Modules/RadiantGi.cs#L91) |
| `FallbackReflectionProbes` / Probe Fallback | BoolParam | scene | candidate / step | false | Normal | [RadiantGi.cs:93](../src/HS2PostProcessing/Modules/RadiantGi.cs#L93) |
| `ProbesIntensity` / Probe Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Conditional | [RadiantGi.cs:94](../src/HS2PostProcessing/Modules/RadiantGi.cs#L94) |
| `FallbackReflectiveShadowMap` / Shadow Map Fallback | BoolParam | scene | candidate / step | false | Normal | [RadiantGi.cs:95](../src/HS2PostProcessing/Modules/RadiantGi.cs#L95) |
| `ReflectiveShadowMapIntensity` / Shadow Map Intensity | FloatParam | scene | candidate / linear | 0.8f; 0f … 1f | Conditional | [RadiantGi.cs:96](../src/HS2PostProcessing/Modules/RadiantGi.cs#L96) |
| `VirtualEmitters` / Virtual Emitters | BoolParam | scene | candidate / step | false | Advanced | [RadiantGi.cs:97](../src/HS2PostProcessing/Modules/RadiantGi.cs#L97) |
| `LimitToVolumeBounds` / Limit To Volume Bounds | BoolParam | scene | candidate / step | false | Advanced | [RadiantGi.cs:98](../src/HS2PostProcessing/Modules/RadiantGi.cs#L98) |
| `StencilCheck` / Stencil Check | BoolParam | scene | candidate / step | false | Advanced | [RadiantGi.cs:99](../src/HS2PostProcessing/Modules/RadiantGi.cs#L99) |
| `StencilValue` / Stencil Value | FloatParam | scene | candidate / linear | 0f; 0f … 255f | Advanced, Conditional | [RadiantGi.cs:100](../src/HS2PostProcessing/Modules/RadiantGi.cs#L100) |
| `StencilCompareFunction` / Stencil Compare | ChoiceParam<CompareFunction> | scene | candidate / step | CompareFunction.NotEqual | Advanced, Conditional | [RadiantGi.cs:101](../src/HS2PostProcessing/Modules/RadiantGi.cs#L101) |
| `DebugView` / Debug View | ChoiceParam<DebugView> | scene | candidate / step | DebugView.None | Advanced | [RadiantGi.cs:107](../src/HS2PostProcessing/Modules/RadiantGi.cs#L107) |
| `DebugDepthMultiplier` / Depth Multiplier | FloatParam | scene | candidate / linear | 10f; 0f … 50f | Advanced | [RadiantGi.cs:111](../src/HS2PostProcessing/Modules/RadiantGi.cs#L111) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [RadiantGi.cs:46](../src/HS2PostProcessing/Modules/RadiantGi.cs#L46) |

## Screen Raindrops (`Raindrop`) — 33

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Status` / Status | ChoiceParam<Status> | scene | candidate / step | Status.Start | Normal | [ScreenRaindrops.cs:26](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L26) |
| `SpawnInterval` / Spawn Interval | VectorParam | scene | candidate / vector | new Vector3(0.05f, 0.2f, 0f) | Normal | [ScreenRaindrops.cs:28](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L28) |
| `SpawnCount` / Drops per Spawn | FloatParam | scene | candidate / linear | 1f; 1f … 3f | Normal | [ScreenRaindrops.cs:29](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L29) |
| `SizeRange` / Drop Size | VectorParam | scene | candidate / vector | new Vector3(50f, 100f, 0f) | Normal | [ScreenRaindrops.cs:30](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L30) |
| `MaxCount` / Max Drops | FloatParam | scene | candidate / linear | 1023f; 100f … 2046f | Normal | [ScreenRaindrops.cs:31](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L31) |
| `InitSizeSpread` / Size Spread | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [ScreenRaindrops.cs:32](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L32) |
| `MoveDirAngle` / Direction | FloatParam | scene | candidate / linear | 0f; -180f … 180f | Normal | [ScreenRaindrops.cs:33](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L33) |
| `Gravity` / Gravity | FloatParam | scene | candidate / linear | 2200f; 0f … 5000f | Advanced | [ScreenRaindrops.cs:35](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L35) |
| `Friction` / Friction | FloatParam | scene | candidate / linear | 4f; 0f … 20f | Advanced | [ScreenRaindrops.cs:36](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L36) |
| `ForceUpdateInterval` / Force Interval | VectorParam | scene | candidate / vector | new Vector3(0.1f, 0.5f, 0f) | Advanced | [ScreenRaindrops.cs:37](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L37) |
| `XVelocity` / Sideways Drift | VectorParam | scene | candidate / vector | new Vector3(0f, 0.3f, 0f) | Advanced | [ScreenRaindrops.cs:38](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L38) |
| `YVelocitySpread` / Speed Spread | FloatParam | scene | candidate / linear | 0.0001f; 0f … 0.01f | Advanced | [ScreenRaindrops.cs:39](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L39) |
| `Evaporate` / Evaporation | FloatParam | scene | candidate / linear | 15f; 0f … 100f | Advanced | [ScreenRaindrops.cs:40](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L40) |
| `SizeShrink` / Shrink Rate | FloatParam | scene | candidate / linear | 0.01f; 0f … 0.1f | Advanced | [ScreenRaindrops.cs:41](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L41) |
| `TrailSizeScale` / Trail Size | VectorParam | scene | candidate / vector | new Vector3(0.3f, 0.5f, 0f) | Normal | [ScreenRaindrops.cs:42](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L42) |
| `TrailDensity` / Trail Density | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Normal | [ScreenRaindrops.cs:43](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L43) |
| `TrailSizeSpread` / Trail Size Spread | FloatParam | scene | candidate / linear | 0.006f; 0f … 0.1f | Advanced | [ScreenRaindrops.cs:44](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L44) |
| `TrailDistance` / Trail Spacing | VectorParam | scene | candidate / vector | new Vector3(15f, 35f, 0f) | Advanced | [ScreenRaindrops.cs:45](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L45) |
| `DropletsRate` / Droplets / s | FloatParam | scene | candidate / linear | 450f; 0f … 1000f | Normal | [ScreenRaindrops.cs:47](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L47) |
| `DropletSize` / Droplet Size | VectorParam | scene | candidate / vector | new Vector3(5f, 30f, 0f) | Normal | [ScreenRaindrops.cs:48](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L48) |
| `WipeRestore` / Wipe Restore | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced | [ScreenRaindrops.cs:49](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L49) |
| `BlurIterations` / Background Blur | FloatParam | scene | candidate / linear | 0f; 0f … 8f | Normal | [ScreenRaindrops.cs:51](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L51) |
| `BlurSize` / Blur Size | FloatParam | scene | candidate / linear | 0.6f; 0.2f … 3f | Normal | [ScreenRaindrops.cs:52](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L52) |
| `BlurDownsample` / Blur Downsample | FloatParam | scene | candidate / linear | 2f; 1f … 8f | Advanced | [ScreenRaindrops.cs:53](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L53) |
| `EnableFog` / Fog | BoolParam | scene | candidate / step | false | Normal | [ScreenRaindrops.cs:54](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L54) |
| `FogColor` / Fog Colour | ColorParam | scene | candidate / color | new Color(0.01f, 0.01f, 0.01f, 1f) | Conditional | [ScreenRaindrops.cs:55](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L55) |
| `FogBlurIterations` / Fog Blur | FloatParam | scene | candidate / linear | 4f; 1f … 10f | Conditional | [ScreenRaindrops.cs:56](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L56) |
| `FogChangeTime` / Fog Build-up (s) | FloatParam | scene | candidate / linear | 15f; 0f … 60f | Conditional | [ScreenRaindrops.cs:57](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L57) |
| `Refraction` / Refraction | VectorParam | scene | candidate / vector | new Vector3(0.4f, 0.6f, 0f) | Normal | [ScreenRaindrops.cs:58](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L58) |
| `LightPosition` / Light Direction | VectorParam | scene | candidate / vector | new Vector3(-1f, -1f, 1f) | Advanced | [ScreenRaindrops.cs:59](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L59) |
| `RaindropColor` / Drop Tint | ColorParam | scene | candidate / color | new Color(0.2f, 0.2f, 0.2f, 0.2f) | Normal | [ScreenRaindrops.cs:60](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L60) |
| `AlphaSmooth` / Edge Smoothing | VectorParam | scene | candidate / vector | new Vector3(0.95f, 1f, 0f) | Advanced | [ScreenRaindrops.cs:61](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L61) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ScreenRaindrops.cs:25](../src/HS2PostProcessing/Modules/ScreenRaindrops.cs#L25) |

## Rain (`Rainy`) — 49

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `RainShape` / Emitter Shape | ChoiceParam<RainyEffect.RainShapeType> | scene | candidate / step | RainyEffect.RainShapeType.Rectangle | Normal | [RainyModule.cs:39](../src/HS2PostProcessing/Modules/RainyModule.cs#L39) |
| `RainVelocity` / Velocity | VectorParam | scene | candidate / vector | new Vector3(0f, -80f, 0f) | Normal | [RainyModule.cs:47](../src/HS2PostProcessing/Modules/RainyModule.cs#L47) |
| `TintColor` / Tint | ColorParam | scene | candidate / color | new Color(0.7f, 0.75f, 0.8f, 0.5f) | Normal | [RainyModule.cs:49](../src/HS2PostProcessing/Modules/RainyModule.cs#L49) |
| `LitColor` / Lit Colour | ColorParam | scene | candidate / color | Color.white | Conditional | [RainyModule.cs:54](../src/HS2PostProcessing/Modules/RainyModule.cs#L54) |
| `WetnessExcludeLayers` / Dry Layers | MaskParam | scene | candidate / step | 0 | Advanced | [RainyModule.cs:78](../src/HS2PostProcessing/Modules/RainyModule.cs#L78) |
| `WetnessTargetPaths` / WetnessTargetPaths | TextParam | scene | adapter / custom-text | — | Normal | [RainyModule.cs:82](../src/HS2PostProcessing/Modules/RainyModule.cs#L82) |
| `GlassTargetPaths` / GlassTargetPaths | TextParam | scene | adapter / custom-text | — | Normal | [RainyModule.cs:83](../src/HS2PostProcessing/Modules/RainyModule.cs#L83) |
| `updateMode` / Update | ChoiceParam<RainyEffect.UpdateMode> | scene | candidate / step | RainyEffect.UpdateMode.EveryFrame | Advanced | [RainyModule.cs:86](../src/HS2PostProcessing/Modules/RainyModule.cs#L86) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [RainyModule.cs:36](../src/HS2PostProcessing/Modules/RainyModule.cs#L36) |
| `Size` / Coverage Area | FloatParam | scene | candidate / linear | 200f; 4f … 2048f | Normal | [RainyModule.cs:37](../src/HS2PostProcessing/Modules/RainyModule.cs#L37) |
| `ShapeScale` / Rain Area | FloatParam | scene | candidate / linear | 170f; 1f … 1000f | Normal | [RainyModule.cs:38](../src/HS2PostProcessing/Modules/RainyModule.cs#L38) |
| `GlobalMultiplier` / Strength | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [RainyModule.cs:41](../src/HS2PostProcessing/Modules/RainyModule.cs#L41) |
| `ParticlesMultiplier` / Particle Amount | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Normal | [RainyModule.cs:42](../src/HS2PostProcessing/Modules/RainyModule.cs#L42) |
| `MaxEmissionRate` / Max Emission | FloatParam | scene | candidate / linear | 6000f; 500f … 60000f | Advanced | [RainyModule.cs:43](../src/HS2PostProcessing/Modules/RainyModule.cs#L43) |
| `MaxRainParticles` / Max Particles | FloatParam | scene | candidate / linear | 0f; 0f … 500000f | Advanced | [RainyModule.cs:44](../src/HS2PostProcessing/Modules/RainyModule.cs#L44) |
| `RainDropSize` / Drop Size | FloatParam | scene | candidate / linear | 1f; 0.25f … 6f | Normal | [RainyModule.cs:45](../src/HS2PostProcessing/Modules/RainyModule.cs#L45) |
| `RainLengthScale` / Length Scale | FloatParam | scene | candidate / linear | 50f; 10f … 150f | Normal | [RainyModule.cs:46](../src/HS2PostProcessing/Modules/RainyModule.cs#L46) |
| `RainPlaybackSpeed` / Playback Speed | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [RainyModule.cs:48](../src/HS2PostProcessing/Modules/RainyModule.cs#L48) |
| `LitRain` / Lit Rain | BoolParam | scene | candidate / step | true | Normal | [RainyModule.cs:51](../src/HS2PostProcessing/Modules/RainyModule.cs#L51) |
| `LitGlossiness` / Smoothness | FloatParam | scene | candidate / linear | 0.9f; 0f … 1f | Conditional | [RainyModule.cs:52](../src/HS2PostProcessing/Modules/RainyModule.cs#L52) |
| `LitRefractionStrength` / Refraction | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Conditional | [RainyModule.cs:53](../src/HS2PostProcessing/Modules/RainyModule.cs#L53) |
| `SplashDroplets` / Splash Droplets | BoolParam | scene | candidate / step | true | Normal | [RainyModule.cs:56](../src/HS2PostProcessing/Modules/RainyModule.cs#L56) |
| `SplashDropletAmount` / Droplet Amount | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Conditional | [RainyModule.cs:57](../src/HS2PostProcessing/Modules/RainyModule.cs#L57) |
| `SplashDropletSize` / Droplet Size | FloatParam | scene | candidate / linear | 1f; 0.25f … 8f | Conditional | [RainyModule.cs:58](../src/HS2PostProcessing/Modules/RainyModule.cs#L58) |
| `SplashDropletSpeed` / Droplet Speed | FloatParam | scene | candidate / linear | 0.15f; 0f … 0.3f | Conditional | [RainyModule.cs:59](../src/HS2PostProcessing/Modules/RainyModule.cs#L59) |
| `SubEmitterProbability` / Splash Probability | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [RainyModule.cs:60](../src/HS2PostProcessing/Modules/RainyModule.cs#L60) |
| `SplashSize` / Splash Size | FloatParam | scene | candidate / linear | 1f; 0.1f … 4f | Advanced | [RainyModule.cs:61](../src/HS2PostProcessing/Modules/RainyModule.cs#L61) |
| `SurfaceMultiplier` / Wetness | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [RainyModule.cs:63](../src/HS2PostProcessing/Modules/RainyModule.cs#L63) |
| `HeightBias` / Height Bias | FloatParam | scene | candidate / linear | 0.2f; 0f … 2f | Normal | [RainyModule.cs:64](../src/HS2PostProcessing/Modules/RainyModule.cs#L64) |
| `ScreenSpaceWetness` / Auto (Screen Space) | BoolParam | scene | candidate / step | true | Normal | [RainyModule.cs:65](../src/HS2PostProcessing/Modules/RainyModule.cs#L65) |
| `AutoTransparentWetness` / Auto (Transparent) | BoolParam | scene | candidate / step | true | Normal | [RainyModule.cs:66](../src/HS2PostProcessing/Modules/RainyModule.cs#L66) |
| `WaterSmoothness` / Water Smoothness | FloatParam | scene | candidate / linear | 0.7f; 0f … 1f | Normal | [RainyModule.cs:67](../src/HS2PostProcessing/Modules/RainyModule.cs#L67) |
| `RippleStrength` / Ripple Strength | FloatParam | scene | candidate / linear | 0.35f; -2f … 2f | Normal | [RainyModule.cs:68](../src/HS2PostProcessing/Modules/RainyModule.cs#L68) |
| `RippleScale` / Ripple Scale | FloatParam | scene | candidate / linear | 2f; 1f … 32f | Normal | [RainyModule.cs:69](../src/HS2PostProcessing/Modules/RainyModule.cs#L69) |
| `RippleDensity` / Ripple Density | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Normal | [RainyModule.cs:70](../src/HS2PostProcessing/Modules/RainyModule.cs#L70) |
| `DropletStrength` / Surface Drops | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [RainyModule.cs:71](../src/HS2PostProcessing/Modules/RainyModule.cs#L71) |
| `SurfaceRaindropSize` / Raindrop Size | FloatParam | scene | candidate / linear | 4f; 0.1f … 8f | Normal |
| `RaindropStrength` / Raindrop Strength | FloatParam | scene | candidate / linear | 4f; 0f … 4f | Normal |
| `RaindropFlipY` / Flip Raindrop Normal | BoolParam | scene | candidate / step | false | Advanced | [RainyModule.cs:74](../src/HS2PostProcessing/Modules/RainyModule.cs#L74) |
| `DropletScale` / Impact Ripple Size | FloatParam | scene | candidate / linear | 2f; 0.25f … 8f | Advanced | [RainyModule.cs:75](../src/HS2PostProcessing/Modules/RainyModule.cs#L75) |
| `DropletSpeed` / Impact Ripple Speed | FloatParam | scene | candidate / linear | 2.5f; 0f … 4f | Advanced | [RainyModule.cs:76](../src/HS2PostProcessing/Modules/RainyModule.cs#L76) |
| `PuddleFlatness` / Puddle Falloff | FloatParam | scene | candidate / linear | 0.65f; 0f … 4f | Normal | [RainyModule.cs:77](../src/HS2PostProcessing/Modules/RainyModule.cs#L77) |
| `FlipCollisionX` / Flip Cover X | BoolParam | scene | candidate / step | false | Advanced | [RainyModule.cs:79](../src/HS2PostProcessing/Modules/RainyModule.cs#L79) |
| `FlipCollisionY` / Flip Cover Y | BoolParam | scene | candidate / step | true | Advanced | [RainyModule.cs:80](../src/HS2PostProcessing/Modules/RainyModule.cs#L80) |
| `WetnessDebugMode` / Debug View | FloatParam | scene | candidate / linear | 0f; 0f … 7f | Advanced | [RainyModule.cs:81](../src/HS2PostProcessing/Modules/RainyModule.cs#L81) |
| `Resolution` / Resolution | FloatParam | scene | candidate / linear | 128f; 32f … 1024f | Advanced | [RainyModule.cs:85](../src/HS2PostProcessing/Modules/RainyModule.cs#L85) |
| `EmitterHeight` / Emitter Height | FloatParam | scene | candidate / linear | 76f; -20f … 100f | Advanced | [RainyModule.cs:88](../src/HS2PostProcessing/Modules/RainyModule.cs#L88) |
| `SnapToCamera` / Follow Camera | BoolParam | scene | candidate / step | true | Advanced | [RainyModule.cs:89](../src/HS2PostProcessing/Modules/RainyModule.cs#L89) |
| `SnapEveryNPixel` / Snap Every N Texels | FloatParam | scene | candidate / linear | 1f; 1f … 16f | Advanced | [RainyModule.cs:90](../src/HS2PostProcessing/Modules/RainyModule.cs#L90) |

## Reflection Probes (`ReflectionProbes`) — 22

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `RefreshMode` / Refresh | ChoiceParam<ReflectionProbeRefreshMode> | object | candidate / step | ReflectionProbeRefreshMode.OnAwake | Conditional | [ReflectionProbes.cs:53](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L53) |
| `Intensity` / Intensity | FloatParam | object | candidate / linear | 1f; 0f … 10f | Normal | [ReflectionProbes.cs:57](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L57) |
| `Importance` / Importance | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [ReflectionProbes.cs:58](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L58) |
| `BoxProjection` / Box Projection | BoolParam | object | candidate / step | false | Normal | [ReflectionProbes.cs:59](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L59) |
| `BlendDistance` / Blend Distance | FloatParam | object | candidate / linear | 1f; 0f … 100f | Normal | [ReflectionProbes.cs:61](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L61) |
| `BoxSize` / Size | VectorParam | object | candidate / vector | new Vector3(10f, 10f, 10f) | Normal | [ReflectionProbes.cs:62](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L62) |
| `BoxOffset` / Offset | VectorParam | object | candidate / vector | Vector3.zero | Normal | [ReflectionProbes.cs:63](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L63) |
| `Resolution` / Resolution | ChoiceParam<Resolution> | object | candidate / step | Resolution.R128 | Conditional | [ReflectionProbes.cs:65](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L65) |
| `HDR` / HDR | BoolParam | object | candidate / step | true | Conditional | [ReflectionProbes.cs:68](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L68) |
| `ClearFlags` / Background | ChoiceParam<ReflectionProbeClearFlags> | object | candidate / step | ReflectionProbeClearFlags.Skybox | Conditional | [ReflectionProbes.cs:69](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L69) |
| `BackgroundColor` / Color | ColorParam | object | candidate / color | new Color(0.19f, 0.3f, 0.47f) | Conditional | [ReflectionProbes.cs:72](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L72) |
| `ShadowDistance` / Shadow Distance | FloatParam | object | candidate / linear | 100f; 0f … 1000f | Advanced, Conditional | [ReflectionProbes.cs:74](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L74) |
| `CullingMask` / Culling Mask | MaskParam | object | candidate / step | -1 | Advanced, Conditional | [ReflectionProbes.cs:75](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L75) |
| `NearClip` / Near Clip | FloatParam | object | candidate / linear | 0.3f; 0.01f … 10f | Advanced, Conditional | [ReflectionProbes.cs:76](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L76) |
| `FarClip` / Far Clip | FloatParam | object | candidate / linear | 1000f; 1f … 10000f | Advanced, Conditional | [ReflectionProbes.cs:77](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L77) |
| `TimeSlicing` / Time Slicing | ChoiceParam<ReflectionProbeTimeSlicingMode> | object | candidate / step | ReflectionProbeTimeSlicingMode.AllFacesAtOnce | Advanced, Conditional | [ReflectionProbes.cs:78](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L78) |
| `DefaultProbe` / Default Probe | ChoiceParam<DefaultMode> | scene | candidate / step | DefaultMode.Auto | Normal | [ReflectionProbes.cs:83](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L83) |
| `Realtime` / Realtime Probes | BoolParam | scene | candidate / step | true | Normal | [ReflectionProbes.cs:86](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L86) |
| `Pulse` / Pulse | BoolParam | scene | candidate / step | false | Normal | [ReflectionProbes.cs:87](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L87) |
| `PulseEvery` / Every (s) | FloatParam | scene | candidate / linear | 2f; 0.25f … 10f | Conditional | [ReflectionProbes.cs:88](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L88) |
| `Outline` / Show Box | BoolParam | scene | candidate / step | false | Normal | [ReflectionProbes.cs:89](../src/HS2PostProcessing/Modules/ReflectionProbes.cs#L89) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## Rendering (`RenderQuality`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `PixelLightCount` / Pixel Lights | FloatParam | scene | candidate / linear | 4f; 0f … 64f | Normal | [CameraRendering.cs:325](../src/HS2PostProcessing/Modules/CameraRendering.cs#L325) |
| `Anisotropic` / Anisotropic Textures | ChoiceParam<AnisotropicFiltering> | scene | candidate / step | AnisotropicFiltering.Enable | Normal | [CameraRendering.cs:327](../src/HS2PostProcessing/Modules/CameraRendering.cs#L327) |
| `LinearLightIntensity` / Linear Light Intensity | BoolParam | scene | candidate / step | false | Normal | [CameraRendering.cs:330](../src/HS2PostProcessing/Modules/CameraRendering.cs#L330) |
| `LightColorTemperature` / Color Temperature | BoolParam | scene | candidate / step | false | Normal | [CameraRendering.cs:332](../src/HS2PostProcessing/Modules/CameraRendering.cs#L332) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [CameraRendering.cs:324](../src/HS2PostProcessing/Modules/CameraRendering.cs#L324) |

## SEGI (`SEGI`) — 41

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `GiGain` / GI Gain | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [Segi.cs:27](../src/HS2PostProcessing/Modules/Segi.cs#L27) |
| `NearLightGain` / Near Light Gain | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [Segi.cs:28](../src/HS2PostProcessing/Modules/Segi.cs#L28) |
| `SkyIntensity` / Sky Intensity | FloatParam | scene | candidate / linear | 0.7f; 0f … 8f | Normal | [Segi.cs:29](../src/HS2PostProcessing/Modules/Segi.cs#L29) |
| `SkyColor` / Sky Colour | ColorParam | scene | candidate / color | Color.grey | Normal | [Segi.cs:30](../src/HS2PostProcessing/Modules/Segi.cs#L30) |
| `SphericalSkylight` / Spherical Sky | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:31](../src/HS2PostProcessing/Modules/Segi.cs#L31) |
| `SoftSunlight` / Soft Sunlight | FloatParam | scene | candidate / linear | 0f; 0f … 16f | Normal | [Segi.cs:32](../src/HS2PostProcessing/Modules/Segi.cs#L32) |
| `InfiniteBounces` / Infinite Bounces | BoolParam | scene | candidate / step | false | Normal | [Segi.cs:33](../src/HS2PostProcessing/Modules/Segi.cs#L33) |
| `SecondaryBounceGain` / Bounce Gain | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Advanced | [Segi.cs:34](../src/HS2PostProcessing/Modules/Segi.cs#L34) |
| `VoxelResolution` / Voxel Resolution | ChoiceParam<SegiEffect.VoxelResolution> | scene | candidate / step | SegiEffect.VoxelResolution.high | Normal | [Segi.cs:36](../src/HS2PostProcessing/Modules/Segi.cs#L36) |
| `VoxelAA` / Voxel AA | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:38](../src/HS2PostProcessing/Modules/Segi.cs#L38) |
| `VoxelSpaceSize` / Voxel Space | FloatParam | scene | candidate / linear | 100f; 1f … 500f | Normal | [Segi.cs:39](../src/HS2PostProcessing/Modules/Segi.cs#L39) |
| `ShadowSpaceSize` / Shadow Space | FloatParam | scene | candidate / linear | 50f; 1f … 500f | Normal | [Segi.cs:40](../src/HS2PostProcessing/Modules/Segi.cs#L40) |
| `InnerOcclusionLayers` / Inner Occlusion Layers | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Advanced | [Segi.cs:41](../src/HS2PostProcessing/Modules/Segi.cs#L41) |
| `GiCullingMask` / Layers | MaskParam | scene | candidate / step | DefaultMask() | Advanced | [Segi.cs:42](../src/HS2PostProcessing/Modules/Segi.cs#L42) |
| `GaussianMipFilter` / Gaussian Mip Filter | BoolParam | scene | candidate / step | true | Advanced | [Segi.cs:43](../src/HS2PostProcessing/Modules/Segi.cs#L43) |
| `UpdateGI` / Update GI | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:44](../src/HS2PostProcessing/Modules/Segi.cs#L44) |
| `UpdateGIRateInt` / Update Every (frames) | FloatParam | scene | candidate / linear | 8f; 1f … 60f | Advanced, Conditional | [Segi.cs:45](../src/HS2PostProcessing/Modules/Segi.cs#L45) |
| `UpdateGIRateFloat` / Update Rate | FloatParam | scene | candidate / linear | 0.125f; 0f … 2f | Advanced, Conditional | [Segi.cs:46](../src/HS2PostProcessing/Modules/Segi.cs#L46) |
| `Cones` / Cones | FloatParam | scene | candidate / linear | 35f; 1f … 128f | Normal | [Segi.cs:48](../src/HS2PostProcessing/Modules/Segi.cs#L48) |
| `ConeTraceSteps` / Steps | FloatParam | scene | candidate / linear | 8f; 1f … 32f | Normal | [Segi.cs:49](../src/HS2PostProcessing/Modules/Segi.cs#L49) |
| `ConeLength` / Cone Length | FloatParam | scene | candidate / linear | 1f; 0.1f … 2f | Normal | [Segi.cs:50](../src/HS2PostProcessing/Modules/Segi.cs#L50) |
| `ConeWidth` / Cone Width | FloatParam | scene | candidate / linear | 4f; 0.5f … 6f | Normal | [Segi.cs:51](../src/HS2PostProcessing/Modules/Segi.cs#L51) |
| `ConeTraceBias` / Trace Bias | FloatParam | scene | candidate / linear | 0.63f; 0f … 4f | Normal | [Segi.cs:52](../src/HS2PostProcessing/Modules/Segi.cs#L52) |
| `SecondaryCones` / Bounce Cones | FloatParam | scene | candidate / linear | 6f; 3f … 16f | Advanced | [Segi.cs:53](../src/HS2PostProcessing/Modules/Segi.cs#L53) |
| `HalfResolution` / Half Resolution | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:54](../src/HS2PostProcessing/Modules/Segi.cs#L54) |
| `StochasticSampling` / Stochastic Sampling | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:55](../src/HS2PostProcessing/Modules/Segi.cs#L55) |
| `UseBilateralFiltering` / Bilateral Filter | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:56](../src/HS2PostProcessing/Modules/Segi.cs#L56) |
| `TemporalBlendWeight` / Temporal Blend | FloatParam | scene | candidate / linear | 0.15f; 0.01f … 1f | Normal | [Segi.cs:57](../src/HS2PostProcessing/Modules/Segi.cs#L57) |
| `OcclusionStrength` / Strength | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [Segi.cs:59](../src/HS2PostProcessing/Modules/Segi.cs#L59) |
| `NearOcclusionStrength` / Near Strength | FloatParam | scene | candidate / linear | 0f; 0f … 4f | Normal | [Segi.cs:60](../src/HS2PostProcessing/Modules/Segi.cs#L60) |
| `FarOcclusionStrength` / Far Strength | FloatParam | scene | candidate / linear | 1f; 0.1f … 4f | Advanced | [Segi.cs:61](../src/HS2PostProcessing/Modules/Segi.cs#L61) |
| `FarthestOcclusionStrength` / Farthest Strength | FloatParam | scene | candidate / linear | 1f; 0.1f … 4f | Advanced | [Segi.cs:62](../src/HS2PostProcessing/Modules/Segi.cs#L62) |
| `OcclusionPower` / Power | FloatParam | scene | candidate / linear | 1f; 0.001f … 4f | Normal | [Segi.cs:63](../src/HS2PostProcessing/Modules/Segi.cs#L63) |
| `SecondaryOcclusionStrength` / Bounce Strength | FloatParam | scene | candidate / linear | 1f; 0.1f … 4f | Advanced | [Segi.cs:64](../src/HS2PostProcessing/Modules/Segi.cs#L64) |
| `DoReflections` / Reflections | BoolParam | scene | candidate / step | true | Normal | [Segi.cs:66](../src/HS2PostProcessing/Modules/Segi.cs#L66) |
| `ReflectionSteps` / Steps | FloatParam | scene | candidate / linear | 32f; 12f … 128f | Conditional | [Segi.cs:67](../src/HS2PostProcessing/Modules/Segi.cs#L67) |
| `ReflectionOcclusionPower` / Occlusion Power | FloatParam | scene | candidate / linear | 0.2f; 0.001f … 4f | Conditional | [Segi.cs:68](../src/HS2PostProcessing/Modules/Segi.cs#L68) |
| `SkyReflectionIntensity` / Sky Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Segi.cs:69](../src/HS2PostProcessing/Modules/Segi.cs#L69) |
| `ReflectionDownsampling` / Half Resolution | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Segi.cs:70](../src/HS2PostProcessing/Modules/Segi.cs#L70) |
| `DebugTools` / Debug | ChoiceParam<SegiEffect.DebugTools> | scene | candidate / step | SegiEffect.DebugTools.Off | Advanced | [Segi.cs:72](../src/HS2PostProcessing/Modules/Segi.cs#L72) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Segi.cs:26](../src/HS2PostProcessing/Modules/Segi.cs#L26) |

## Screen Space Reflections (`SSR`) — 27

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Engine` / Engine | ChoiceParam<Engine> | scene | candidate / step | Engine.Standard | Normal | [ScreenSpaceReflections.cs:40](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L40) |
| `Preset` / Quality | ChoiceParam<ScreenSpaceReflectionPreset> | scene | candidate / step | ScreenSpaceReflectionPreset.Medium | Conditional | [ScreenSpaceReflections.cs:44](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L44) |
| `MaxIterations` / Steps | FloatParam | scene | candidate / linear | 64f; 0f … 256f | Conditional | [ScreenSpaceReflections.cs:53](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L53) |
| `Thickness` / Thickness | FloatParam | scene | candidate / linear | 8f; 1f … 64f | Conditional | [ScreenSpaceReflections.cs:54](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L54) |
| `Resolution` / Resolution | ChoiceParam<ScreenSpaceReflectionResolution> | scene | candidate / step | ScreenSpaceReflectionResolution.FullSize | Conditional | [ScreenSpaceReflections.cs:55](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L55) |
| `MaxDistance` / Distance | FloatParam | scene | candidate / linear | 100f; 1f … 1000f | Conditional | [ScreenSpaceReflections.cs:58](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L58) |
| `DistanceFade` / Distance Fade | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:59](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L59) |
| `EdgeFade` / Edge Fade | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:60](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L60) |
| `SIntensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:63](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L63) |
| `SRayDistance` / Ray Steps | FloatParam | scene | candidate / linear | 70f; 1f … 100f | Conditional | [ScreenSpaceReflections.cs:64](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L64) |
| `SThickness` / Thickness | FloatParam | scene | candidate / linear | 0.2f; 0.01f … 1f | Conditional | [ScreenSpaceReflections.cs:65](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L65) |
| `SBrdfBias` / BRDF Bias | FloatParam | scene | candidate / linear | 0.7f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:66](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L66) |
| `SRaycastHalf` / Half-Res Rays | BoolParam | scene | candidate / step | false | Advanced, Conditional | [ScreenSpaceReflections.cs:67](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L67) |
| `SResolveHalf` / Half-Res Resolve | BoolParam | scene | candidate / step | false | Advanced, Conditional | [ScreenSpaceReflections.cs:68](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L68) |
| `SNormalization` / Normalization | BoolParam | scene | candidate / step | true | Advanced, Conditional | [ScreenSpaceReflections.cs:69](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L69) |
| `SMipMap` / Mip Maps | BoolParam | scene | candidate / step | true | Advanced, Conditional | [ScreenSpaceReflections.cs:70](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L70) |
| `SBlur` / Blur | BoolParam | scene | candidate / step | false | Advanced, Conditional | [ScreenSpaceReflections.cs:71](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L71) |
| `SBlurHigh` / High Quality Blur | BoolParam | scene | candidate / step | true | Advanced, Conditional | [ScreenSpaceReflections.cs:72](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L72) |
| `STemporal` / Temporal | BoolParam | scene | candidate / step | true | Conditional | [ScreenSpaceReflections.cs:73](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L73) |
| `SBounces` / Multiple Bounces | BoolParam | scene | candidate / step | true | Conditional | [ScreenSpaceReflections.cs:74](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L74) |
| `SResponseMin` / Response Min | FloatParam | scene | candidate / linear | 0.85f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:75](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L75) |
| `SResponseMax` / Response Max | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:76](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L76) |
| `SFresnel` / Fresnel | BoolParam | scene | candidate / step | true | Conditional | [ScreenSpaceReflections.cs:77](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L77) |
| `SScreenFade` / Edge Fade | FloatParam | scene | candidate / linear | 0.25f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:78](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L78) |
| `SSmoothnessRange` / Smoothness Range | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [ScreenSpaceReflections.cs:79](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L79) |
| `SDebug` / Debug | ChoiceParam<SSRDebugPass> | scene | candidate / step | SSRDebugPass.Combine | Advanced, Conditional | [ScreenSpaceReflections.cs:80](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L80) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ScreenSpaceReflections.cs:39](../src/HS2PostProcessing/Modules/ScreenSpaceReflections.cs#L39) |

## Scan Line Jitter (`ScanLineJitter`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Direction` / Direction | ChoiceParam<Direction> | scene | candidate / step | Direction.Horizontal | Normal | [Glitch.cs:258](../src/HS2PostProcessing/Modules/Glitch.cs#L258) |
| `Interval` / Interval | ChoiceParam<Interval> | scene | candidate / step | Interval.Random | Normal | [Glitch.cs:260](../src/HS2PostProcessing/Modules/Glitch.cs#L260) |
| `Frequency` / Frequency | FloatParam | scene | candidate / linear | 1f; 0f … 25f | Conditional | [Glitch.cs:262](../src/HS2PostProcessing/Modules/Glitch.cs#L262) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Normal | [Glitch.cs:263](../src/HS2PostProcessing/Modules/Glitch.cs#L263) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Glitch.cs:257](../src/HS2PostProcessing/Modules/Glitch.cs#L257) |

## Screenshot (`Screenshot`) — 16

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `WarmupFrames` / Warmup Frames | FloatParam | scene | exclude / linear | 32f; 1f … 60f | Normal | [Screenshot.cs:60](../src/HS2PostProcessing/Modules/Screenshot.cs#L60) |
| `ShadowCascades` / Shadow Cascades | ChoiceParam<Cascades> | scene | exclude / step | Cascades.NoOverride | Normal | [Screenshot.cs:65](../src/HS2PostProcessing/Modules/Screenshot.cs#L65) |
| `ShadowResolution` / Shadow Resolution | ChoiceParam<ShadowSize> | scene | exclude / step | ShadowSize.NoOverride | Normal | [Screenshot.cs:71](../src/HS2PostProcessing/Modules/Screenshot.cs#L71) |
| `FullResGi` / Hi-Res GI | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:78](../src/HS2PostProcessing/Modules/Screenshot.cs#L78) |
| `FullResSss` / Fullscreen SSS | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:79](../src/HS2PostProcessing/Modules/Screenshot.cs#L79) |
| `HiResNgss` / Hi-Res NGSS | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:80](../src/HS2PostProcessing/Modules/Screenshot.cs#L80) |
| `HiResProbes` / Hi-Res Reflection Probes | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:81](../src/HS2PostProcessing/Modules/Screenshot.cs#L81) |
| `HiResSsr` / Hi-Res SSR | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:82](../src/HS2PostProcessing/Modules/Screenshot.cs#L82) |
| `HiResVolumetrics` / Hi-Res Volumetrics | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:83](../src/HS2PostProcessing/Modules/Screenshot.cs#L83) |
| `HiResPlanar` / Hi-Res Planar Reflection | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:84](../src/HS2PostProcessing/Modules/Screenshot.cs#L84) |
| `CtaaSupersampling` / CTAA Supersampling | BoolParam | scene | exclude / step | false | Normal | [Screenshot.cs:86](../src/HS2PostProcessing/Modules/Screenshot.cs#L86) |
| `VideoCtaaSubPasses` / Video Sub-Passes | FloatParam | scene | exclude / linear | 4f; 1f … 8f | Normal | [Screenshot.cs:88](../src/HS2PostProcessing/Modules/Screenshot.cs#L88) |
| `AlphaMsaa` / Alpha Mask MSAA | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:90](../src/HS2PostProcessing/Modules/Screenshot.cs#L90) |
| `SceneThumbnail` / Scene Thumbnail | ChoiceParam<Thumbnail> | scene | exclude / step | Thumbnail.Double | Normal | [Screenshot.cs:94](../src/HS2PostProcessing/Modules/Screenshot.cs#L94) |
| `MakerCard` / Maker Card | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:98](../src/HS2PostProcessing/Modules/Screenshot.cs#L98) |
| `Enabled` / Enabled | BoolParam | scene | exclude / step | true | Normal | [Screenshot.cs:59](../src/HS2PostProcessing/Modules/Screenshot.cs#L59) |

## Shadow Quality (`ShadowQuality`) — 8

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Shadows` / Shadows | ChoiceParam<UnityEngine.ShadowQuality> | scene | candidate / step | UnityEngine.ShadowQuality.All | Normal | [Environment.cs:319](../src/HS2PostProcessing/Modules/Environment.cs#L319) |
| `Resolution` / Resolution | ChoiceParam<ShadowResolution> | scene | candidate / step | ShadowResolution.VeryHigh | Normal | [Environment.cs:322](../src/HS2PostProcessing/Modules/Environment.cs#L322) |
| `Distance` / Distance | FloatParam | scene | candidate / linear | 100f; 1f … 1000f | Normal | [Environment.cs:325](../src/HS2PostProcessing/Modules/Environment.cs#L325) |
| `Cascades` / Cascades | ChoiceParam<Cascades> | scene | candidate / step | Cascades.Four | Normal | [Environment.cs:326](../src/HS2PostProcessing/Modules/Environment.cs#L326) |
| `Projection` / Projection | ChoiceParam<ShadowProjection> | scene | candidate / step | ShadowProjection.StableFit | Advanced | [Environment.cs:328](../src/HS2PostProcessing/Modules/Environment.cs#L328) |
| `NearPlaneOffset` / Near Offset | FloatParam | scene | candidate / linear | 3f; 0f … 10f | Advanced | [Environment.cs:331](../src/HS2PostProcessing/Modules/Environment.cs#L331) |
| `ShadowmaskMode` / Shadowmask | ChoiceParam<ShadowmaskMode> | scene | candidate / step | ShadowmaskMode.DistanceShadowmask | Advanced | [Environment.cs:332](../src/HS2PostProcessing/Modules/Environment.cs#L332) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Environment.cs:318](../src/HS2PostProcessing/Modules/Environment.cs#L318) |

## Sharpen (`Sharpen`) — 5

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Method` / Method | ChoiceParam<Method> | scene | candidate / step | Method.Threshold | Normal | [Effects.cs:30](../src/HS2PostProcessing/Modules/Effects.cs#L30) |
| `Strength` / Strength | FloatParam | scene | candidate / linear | 0.5f; 0f … 5f | Conditional | [Effects.cs:33](../src/HS2PostProcessing/Modules/Effects.cs#L33) |
| `Threshold` / Threshold | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Conditional | [Effects.cs:34](../src/HS2PostProcessing/Modules/Effects.cs#L34) |
| `Sharpness` / Sharpness | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Effects.cs:35](../src/HS2PostProcessing/Modules/Effects.cs#L35) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Effects.cs:29](../src/HS2PostProcessing/Modules/Effects.cs#L29) |

## Shiny SSRR (`ShinySSRR`) — 33

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [ShinySsrrModule.cs:30](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L30) |
| `SmoothnessThreshold` / Min Smoothness | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Normal | [ShinySsrrModule.cs:31](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L31) |
| `MinIntensity` / Min Intensity | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Normal | [ShinySsrrModule.cs:32](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L32) |
| `MaxIntensity` / Max Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [ShinySsrrModule.cs:33](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L33) |
| `Fresnel` / Fresnel | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [ShinySsrrModule.cs:34](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L34) |
| `Decay` / Decay | FloatParam | scene | candidate / linear | 0.2f; 0f … 4f | Normal | [ShinySsrrModule.cs:35](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L35) |
| `SampleCount` / Samples | FloatParam | scene | candidate / linear | 128f; 4f … 128f | Normal | [ShinySsrrModule.cs:37](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L37) |
| `MaxRayLength` / Max Ray Length | FloatParam | scene | candidate / linear | 64f; 1f … 64f | Normal | [ShinySsrrModule.cs:38](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L38) |
| `BinarySearch` / Refinement | FloatParam | scene | candidate / linear | 16f; 1f … 16f | Normal | [ShinySsrrModule.cs:39](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L39) |
| `Thickness` / Thickness | FloatParam | scene | candidate / linear | 1f; 0.01f … 1f | Normal | [ShinySsrrModule.cs:40](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L40) |
| `ComputeBackFaces` / Back Faces | BoolParam | scene | candidate / step | true | Normal | [ShinySsrrModule.cs:41](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L41) |
| `ThicknessMinimum` / Min Thickness | FloatParam | scene | candidate / linear | 0.16f; 0.1f … 1f | Conditional | [ShinySsrrModule.cs:42](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L42) |
| `RefineThickness` / Refine Thickness | BoolParam | scene | candidate / step | false | Normal | [ShinySsrrModule.cs:43](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L43) |
| `ThicknessFine` / Fine Thickness | FloatParam | scene | candidate / linear | 0.05f; 0.005f … 1f | Conditional | [ShinySsrrModule.cs:44](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L44) |
| `Jitter` / Jitter | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Normal | [ShinySsrrModule.cs:45](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L45) |
| `AnimatedJitter` / Animated Jitter | BoolParam | scene | candidate / step | true | Conditional | [ShinySsrrModule.cs:46](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L46) |
| `Downsampling` / Downsampling | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Normal | [ShinySsrrModule.cs:47](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L47) |
| `TemporalFilter` / Temporal Filter | BoolParam | scene | candidate / step | true | Normal | [ShinySsrrModule.cs:49](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L49) |
| `ResponseSpeed` / Response Speed | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [ShinySsrrModule.cs:50](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L50) |
| `Fuzzyness` / Fuzzyness | FloatParam | scene | candidate / linear | 0.35f; 0f … 1f | Normal | [ShinySsrrModule.cs:51](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L51) |
| `ContactHardening` / Contact Hardening | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [ShinySsrrModule.cs:52](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L52) |
| `MinimumBlur` / Min Blur | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Normal | [ShinySsrrModule.cs:53](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L53) |
| `BlurDownsampling` / Blur Downsampling | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Normal | [ShinySsrrModule.cs:54](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L54) |
| `SpecularControl` / Specular Control | BoolParam | scene | candidate / step | false | Advanced | [ShinySsrrModule.cs:55](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L55) |
| `SpecularSoftenPower` / Soften Power | FloatParam | scene | candidate / linear | 15f; 0f … 32f | Advanced, Conditional | [ShinySsrrModule.cs:56](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L56) |
| `VignetteSize` / Edge Fade Size | FloatParam | scene | candidate / linear | 1f; 0.5f … 2f | Advanced | [ShinySsrrModule.cs:57](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L57) |
| `VignettePower` / Edge Fade Power | FloatParam | scene | candidate / linear | 1f; 0.1f … 10f | Advanced | [ShinySsrrModule.cs:58](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L58) |
| `Output` / Output | ChoiceParam<ShinySsrr.OutputMode> | scene | candidate / step | ShinySsrr.OutputMode.Final | Advanced | [ShinySsrrModule.cs:59](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L59) |
| `LowPrecision` / Low Precision | BoolParam | scene | candidate / step | false | Advanced | [ShinySsrrModule.cs:62](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L62) |
| `StopNaN` / Stop NaN | BoolParam | scene | candidate / step | false | Advanced | [ShinySsrrModule.cs:63](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L63) |
| `StencilCheck` / Stencil Check | BoolParam | scene | candidate / step | false | Advanced | [ShinySsrrModule.cs:64](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L64) |
| `StencilValue` / Stencil Value | FloatParam | scene | candidate / linear | 1f; 0f … 255f | Advanced, Conditional | [ShinySsrrModule.cs:65](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L65) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [ShinySsrrModule.cs:29](../src/HS2PostProcessing/Modules/ShinySsrrModule.cs#L29) |

## Skin Settings (`Skin`) — 7

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `SubsurfaceAlbedoOpacity` / Subsurface Opacity | FloatParam | scene | candidate / linear | 0.35f; 0f … 1f | Normal | [Skin.cs:284](../src/HS2PostProcessing/Modules/Skin.cs#L284) |
| `SubsurfaceAlbedoSaturation` / Subsurface Saturation | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Skin.cs:285](../src/HS2PostProcessing/Modules/Skin.cs#L285) |
| `SSSIntensity` / Skin Intensity | FloatParam | scene | candidate / linear | 1.3f; 0f … 10f | Normal | [Skin.cs:286](../src/HS2PostProcessing/Modules/Skin.cs#L286) |
| `TransAmbient` / Ambient Translucency | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Normal | [Skin.cs:287](../src/HS2PostProcessing/Modules/Skin.cs#L287) |
| `TransDirect` / Direct Translucency | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Skin.cs:288](../src/HS2PostProcessing/Modules/Skin.cs#L288) |
| `ScatteringScale` / Scattering Scale | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced | [Skin.cs:289](../src/HS2PostProcessing/Modules/Skin.cs#L289) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Skin.cs:283](../src/HS2PostProcessing/Modules/Skin.cs#L283) |

## Subsurface Scattering (`SkinScattering`) — 45

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Engine` / Engine | ChoiceParam<Engine> | scene | candidate / step | Engine.HSSSS | Normal | [Skin.cs:47](../src/HS2PostProcessing/Modules/Skin.cs#L47) |
| `ScreenSpaceSSS` / Screen Space Blur | BoolParam | scene | candidate / step | true | Conditional | [Skin.cs:52](../src/HS2PostProcessing/Modules/Skin.cs#L52) |
| `BlurRadius` / Blur Radius | FloatParam | scene | candidate / linear | 50f; 0f … 200f | Conditional | [Skin.cs:54](../src/HS2PostProcessing/Modules/Skin.cs#L54) |
| `BlurDepthRange` / Blur Depth Range | FloatParam | scene | candidate / linear | 0f; 0f … 5f | Conditional | [Skin.cs:55](../src/HS2PostProcessing/Modules/Skin.cs#L55) |
| `BlurIterations` / Blur Iterations | FloatParam | scene | candidate / linear | 3f; 1f … 10f | Conditional | [Skin.cs:56](../src/HS2PostProcessing/Modules/Skin.cs#L56) |
| `DepthTest` / Depth Test | FloatParam | scene | candidate / linear | 0.85f; 0f … 1f | Conditional | [Skin.cs:57](../src/HS2PostProcessing/Modules/Skin.cs#L57) |
| `NormalTest` / Normal Test | FloatParam | scene | candidate / linear | 0.85f; 0f … 1f | Conditional | [Skin.cs:58](../src/HS2PostProcessing/Modules/Skin.cs#L58) |
| `BlurAlbedo` / Blur Albedo | BoolParam | scene | candidate / step | false | Conditional | [Skin.cs:59](../src/HS2PostProcessing/Modules/Skin.cs#L59) |
| `BakedThickness` / Baked Thickness | BoolParam | scene | candidate / step | true | Conditional | [Skin.cs:60](../src/HS2PostProcessing/Modules/Skin.cs#L60) |
| `TransWeight` / Weight | FloatParam | scene | candidate / linear | 1f; 0f … 25f | Conditional | [Skin.cs:61](../src/HS2PostProcessing/Modules/Skin.cs#L61) |
| `TransShadowWeight` / Shadow Weight | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Skin.cs:62](../src/HS2PostProcessing/Modules/Skin.cs#L62) |
| `TransDistortion` / Distortion | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Skin.cs:63](../src/HS2PostProcessing/Modules/Skin.cs#L63) |
| `TransFalloff` / Falloff | FloatParam | scene | candidate / linear | 2f; 0f … 10f | Conditional | [Skin.cs:64](../src/HS2PostProcessing/Modules/Skin.cs#L64) |
| `ThicknessBias` / Thickness Bias | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Skin.cs:65](../src/HS2PostProcessing/Modules/Skin.cs#L65) |
| `TransAbsorption` / Absorption | VectorParam | scene | candidate / vector | new Vector3(-8f, -48f, -64f) | Advanced, Conditional | [Skin.cs:66](../src/HS2PostProcessing/Modules/Skin.cs#L66) |
| `LutProfile` / LUT Profile | ChoiceParam<DeferredRenderer.LUTProfile> | scene | candidate / step | DeferredRenderer.LUTProfile.none | Conditional | [Skin.cs:67](../src/HS2PostProcessing/Modules/Skin.cs#L67) |
| `LutIntensity` / Intensity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Conditional | [Skin.cs:70](../src/HS2PostProcessing/Modules/Skin.cs#L70) |
| `LutBias` / Bias | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Skin.cs:71](../src/HS2PostProcessing/Modules/Skin.cs#L71) |
| `LutScale` / Scale | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Skin.cs:72](../src/HS2PostProcessing/Modules/Skin.cs#L72) |
| `ShadowLutBias` / Shadow Bias | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Skin.cs:73](../src/HS2PostProcessing/Modules/Skin.cs#L73) |
| `ShadowLutScale` / Shadow Scale | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Skin.cs:74](../src/HS2PostProcessing/Modules/Skin.cs#L74) |
| `BlurWeight` / Blur Weight | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Skin.cs:75](../src/HS2PostProcessing/Modules/Skin.cs#L75) |
| `ColorBleed` / Colour Bleed | VectorParam | scene | candidate / vector | new Vector3(0.4f, 0.15f, 0.2f) | Advanced, Conditional | [Skin.cs:76](../src/HS2PostProcessing/Modules/Skin.cs#L76) |
| `SBlurSize` / Blur Size | FloatParam | scene | candidate / linear | 2.5f; 0f … 10f | Conditional | [Skin.cs:79](../src/HS2PostProcessing/Modules/Skin.cs#L79) |
| `SProfilePerObject` / Profile per Object | BoolParam | scene | candidate / step | true | Conditional | [Skin.cs:80](../src/HS2PostProcessing/Modules/Skin.cs#L80) |
| `SColor` / Scattering Colour | ColorParam | scene | candidate / color | Color.red | Conditional | [Skin.cs:81](../src/HS2PostProcessing/Modules/Skin.cs#L81) |
| `SIterations` / Iterations | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Skin.cs:82](../src/HS2PostProcessing/Modules/Skin.cs#L82) |
| `SShaderIterations` / Shader Iterations | FloatParam | scene | candidate / linear | 1f; 1f … 20f | Conditional | [Skin.cs:83](../src/HS2PostProcessing/Modules/Skin.cs#L83) |
| `SDownscale` / Downscale | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Conditional | [Skin.cs:84](../src/HS2PostProcessing/Modules/Skin.cs#L84) |
| `SMaxDistance` / Max Distance | FloatParam | scene | candidate / linear | 10000f; 0f … 10000f | Advanced, Conditional | [Skin.cs:85](../src/HS2PostProcessing/Modules/Skin.cs#L85) |
| `SLayers` / Layers | MaskParam | scene | candidate / step | DefaultLayers() | Advanced, Conditional | [Skin.cs:86](../src/HS2PostProcessing/Modules/Skin.cs#L86) |
| `SDither` / Dither | BoolParam | scene | candidate / step | false | Conditional | [Skin.cs:87](../src/HS2PostProcessing/Modules/Skin.cs#L87) |
| `SDitherIntensity` / Dither Intensity | FloatParam | scene | candidate / linear | 0f; 0f … 5f | Conditional | [Skin.cs:88](../src/HS2PostProcessing/Modules/Skin.cs#L88) |
| `SDitherScale` / Dither Scale | FloatParam | scene | candidate / linear | 1f; 1f … 100f | Conditional | [Skin.cs:89](../src/HS2PostProcessing/Modules/Skin.cs#L89) |
| `SDepthTest` / Depth Test | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Advanced, Conditional | [Skin.cs:90](../src/HS2PostProcessing/Modules/Skin.cs#L90) |
| `SNormalTest` / Normal Test | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Advanced, Conditional | [Skin.cs:91](../src/HS2PostProcessing/Modules/Skin.cs#L91) |
| `SEdgeDither` / Edge Test on Dither | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Skin.cs:92](../src/HS2PostProcessing/Modules/Skin.cs#L92) |
| `SFixLeaks` / Fix Pixel Leaks | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Skin.cs:93](../src/HS2PostProcessing/Modules/Skin.cs#L93) |
| `SEdgeOffset` / Leak Normal Test | FloatParam | scene | candidate / linear | 1.1f; 1f … 1.2f | Advanced, Conditional | [Skin.cs:94](../src/HS2PostProcessing/Modules/Skin.cs#L94) |
| `SProfileTest` / Profile Test | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Skin.cs:95](../src/HS2PostProcessing/Modules/Skin.cs#L95) |
| `SProfileColorTest` / Profile Colour Test | FloatParam | scene | candidate / linear | 0.05f; 0f … 1f | Advanced, Conditional | [Skin.cs:96](../src/HS2PostProcessing/Modules/Skin.cs#L96) |
| `SProfileRadiusTest` / Profile Radius Test | FloatParam | scene | candidate / linear | 0.05f; 0f … 1f | Advanced, Conditional | [Skin.cs:97](../src/HS2PostProcessing/Modules/Skin.cs#L97) |
| `SViewBuffer` / View Buffer | ChoiceParam<SSS.ToggleTexture> | scene | candidate / step | SSS.ToggleTexture.None | Advanced, Conditional | [Skin.cs:98](../src/HS2PostProcessing/Modules/Skin.cs#L98) |
| `SDebugDistance` / Debug Distance | BoolParam | scene | candidate / step | false | Advanced, Conditional | [Skin.cs:101](../src/HS2PostProcessing/Modules/Skin.cs#L101) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Skin.cs:46](../src/HS2PostProcessing/Modules/Skin.cs#L46) |

## Skybox (`Sky`) — 93

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Skybox` / Skybox | FileParam | scene | adapter / asset-step | — | Conditional | [Sky.cs:81](../src/HS2PostProcessing/Modules/Sky.cs#L81) |
| `AmbientIntensity` / Intensity | FloatParam | scene | alias / linear | light.Default; light.Min … light.Max | Conditional | [Sky.cs:88](../src/HS2PostProcessing/Modules/Sky.cs#L88) |
| `Exposure` / Exposure | FloatParam | scene | candidate / linear | 1f; 0f … 8f | Conditional | [Sky.cs:105](../src/HS2PostProcessing/Modules/Sky.cs#L105) |
| `Rotation` / Rotation | FloatParam | scene | candidate / linear | 0f; 0f … 360f | Conditional | [Sky.cs:106](../src/HS2PostProcessing/Modules/Sky.cs#L106) |
| `Tint` / Tint | ColorParam | scene | candidate / color | new Color(0.5f, 0.5f, 0.5f) | Conditional | [Sky.cs:107](../src/HS2PostProcessing/Modules/Sky.cs#L107) |
| `GroundProjection` / Ground Projection | BoolParam | scene | candidate / step | false | Conditional | [Sky.cs:110](../src/HS2PostProcessing/Modules/Sky.cs#L110) |
| `SunDisk` / Sun | ChoiceParam<SunDisk> | scene | candidate / step | SunDisk.HighQuality | Conditional | [Sky.cs:125](../src/HS2PostProcessing/Modules/Sky.cs#L125) |
| `Horizon` / Horizon | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:112](../src/HS2PostProcessing/Modules/Sky.cs#L112) |
| `Scale` / Scale | FloatParam | scene | candidate / linear | -30f; -50f … 50f | Conditional | [Sky.cs:113](../src/HS2PostProcessing/Modules/Sky.cs#L113) |
| `RotationZ` / Rotation Z | FloatParam | scene | candidate / linear | 0f; -180f … 180f | Conditional | [Sky.cs:114](../src/HS2PostProcessing/Modules/Sky.cs#L114) |
| `Temperature` / Temperature | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [Sky.cs:115](../src/HS2PostProcessing/Modules/Sky.cs#L115) |
| `TintBalance` / Tint | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Conditional | [Sky.cs:116](../src/HS2PostProcessing/Modules/Sky.cs#L116) |
| `Vibrance` / Vibrance | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:117](../src/HS2PostProcessing/Modules/Sky.cs#L117) |
| `Perceptual` / Perceptual | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Sky.cs:118](../src/HS2PostProcessing/Modules/Sky.cs#L118) |
| `Hue` / Hue | FloatParam | scene | candidate / linear | 0f; -180f … 180f | Conditional | [Sky.cs:119](../src/HS2PostProcessing/Modules/Sky.cs#L119) |
| `Offset` / Offset | FloatParam | scene | candidate / linear | 0f; 0f … 1f | Conditional | [Sky.cs:120](../src/HS2PostProcessing/Modules/Sky.cs#L120) |
| `Power` / Power | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:121](../src/HS2PostProcessing/Modules/Sky.cs#L121) |
| `Slope` / Slope | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:122](../src/HS2PostProcessing/Modules/Sky.cs#L122) |
| `SunSize` / Sun Size | FloatParam | scene | candidate / linear | 0.04f; 0f … 1f | Conditional | [Sky.cs:127](../src/HS2PostProcessing/Modules/Sky.cs#L127) |
| `SunSizeConvergence` / Sun Convergence | FloatParam | scene | candidate / linear | 5f; 1f … 10f | Conditional | [Sky.cs:128](../src/HS2PostProcessing/Modules/Sky.cs#L128) |
| `AtmosphereThickness` / Atmosphere | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Sky.cs:129](../src/HS2PostProcessing/Modules/Sky.cs#L129) |
| `SkyTint` / Sky Tint | ColorParam | scene | candidate / color | ColorParam.Rgb(0x808080) | Conditional | [Sky.cs:130](../src/HS2PostProcessing/Modules/Sky.cs#L130) |
| `GroundTint` / Ground | ColorParam | scene | candidate / color | ColorParam.Rgb(0x5E5957) | Conditional | [Sky.cs:131](../src/HS2PostProcessing/Modules/Sky.cs#L131) |
| `ColorA` / Colour A | ColorParam | scene | candidate / color | ColorParam.Rgb(0xFFFFFF) | Conditional | [Sky.cs:134](../src/HS2PostProcessing/Modules/Sky.cs#L134) |
| `IntensityA` / Intensity A | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:135](../src/HS2PostProcessing/Modules/Sky.cs#L135) |
| `DirectionA` / Direction A | VectorParam | scene | candidate / vector | new Vector3(0f, 1f, 0f) | Conditional | [Sky.cs:136](../src/HS2PostProcessing/Modules/Sky.cs#L136) |
| `ColorB` / Colour B | ColorParam | scene | candidate / color | ColorParam.Rgb(0x404040) | Conditional | [Sky.cs:137](../src/HS2PostProcessing/Modules/Sky.cs#L137) |
| `IntensityB` / Intensity B | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:138](../src/HS2PostProcessing/Modules/Sky.cs#L138) |
| `DirectionB` / Direction B | VectorParam | scene | candidate / vector | new Vector3(0f, -1f, 0f) | Conditional | [Sky.cs:139](../src/HS2PostProcessing/Modules/Sky.cs#L139) |
| `Color1` / Colour 1 | ColorParam | scene | candidate / color | ColorParam.Rgb(colours[0]) | Conditional | [Sky.cs:147](../src/HS2PostProcessing/Modules/Sky.cs#L147) |
| `Color2` / Colour 2 | ColorParam | scene | candidate / color | ColorParam.Rgb(colours[1]) | Conditional | [Sky.cs:147](../src/HS2PostProcessing/Modules/Sky.cs#L147) |
| `Color3` / Colour 3 | ColorParam | scene | candidate / color | ColorParam.Rgb(colours[2]) | Conditional | [Sky.cs:147](../src/HS2PostProcessing/Modules/Sky.cs#L147) |
| `Color4` / Colour 4 | ColorParam | scene | candidate / color | ColorParam.Rgb(colours[3]) | Conditional | [Sky.cs:147](../src/HS2PostProcessing/Modules/Sky.cs#L147) |
| `Direction1` / Direction 1 | VectorParam | scene | candidate / vector | directions[0] | Conditional | [Sky.cs:150](../src/HS2PostProcessing/Modules/Sky.cs#L150) |
| `Direction2` / Direction 2 | VectorParam | scene | candidate / vector | directions[1] | Conditional | [Sky.cs:150](../src/HS2PostProcessing/Modules/Sky.cs#L150) |
| `Direction3` / Direction 3 | VectorParam | scene | candidate / vector | directions[2] | Conditional | [Sky.cs:150](../src/HS2PostProcessing/Modules/Sky.cs#L150) |
| `Direction4` / Direction 4 | VectorParam | scene | candidate / vector | directions[3] | Conditional | [Sky.cs:150](../src/HS2PostProcessing/Modules/Sky.cs#L150) |
| `Exponent1` / Exponent 1 | FloatParam | scene | candidate / linear | 1f; 0f … 40f | Conditional | [Sky.cs:151](../src/HS2PostProcessing/Modules/Sky.cs#L151) |
| `Exponent2` / Exponent 2 | FloatParam | scene | candidate / linear | 1f; 0f … 40f | Conditional | [Sky.cs:151](../src/HS2PostProcessing/Modules/Sky.cs#L151) |
| `Exponent3` / Exponent 3 | FloatParam | scene | candidate / linear | 1f; 0f … 40f | Conditional | [Sky.cs:151](../src/HS2PostProcessing/Modules/Sky.cs#L151) |
| `Exponent4` / Exponent 4 | FloatParam | scene | candidate / linear | 1f; 0f … 40f | Conditional | [Sky.cs:151](../src/HS2PostProcessing/Modules/Sky.cs#L151) |
| `Top` / North Pole | ColorParam | scene | candidate / color | ColorParam.Rgb(0x6A93C6) | Conditional | [Sky.cs:155](../src/HS2PostProcessing/Modules/Sky.cs#L155) |
| `Middle` / Equator | ColorParam | scene | candidate / color | ColorParam.Rgb(0xC9CED6) | Conditional | [Sky.cs:156](../src/HS2PostProcessing/Modules/Sky.cs#L156) |
| `Bottom` / South Pole | ColorParam | scene | candidate / color | ColorParam.Rgb(0x4B4A48) | Conditional | [Sky.cs:157](../src/HS2PostProcessing/Modules/Sky.cs#L157) |
| `SunColor` / Sun Colour | ColorParam | scene | candidate / color | ColorParam.Rgb(0xFFF2D9) | Conditional | [Sky.cs:161](../src/HS2PostProcessing/Modules/Sky.cs#L161) |
| `SunMin` / Sun Min | FloatParam | scene | candidate / linear | 0.005f; 0f … 0.02f | Conditional | [Sky.cs:162](../src/HS2PostProcessing/Modules/Sky.cs#L162) |
| `SunMax` / Sun Max | FloatParam | scene | candidate / linear | 0.99f; 0.9f … 1f | Conditional | [Sky.cs:163](../src/HS2PostProcessing/Modules/Sky.cs#L163) |
| `SunGlow` / Sun Glow | FloatParam | scene | candidate / linear | 0.05f; 0f … 0.2f | Conditional | [Sky.cs:164](../src/HS2PostProcessing/Modules/Sky.cs#L164) |
| `AtmosphereStart` / Atmosphere Start | FloatParam | scene | candidate / linear | 0f; -0.2f … 0.2f | Conditional | [Sky.cs:165](../src/HS2PostProcessing/Modules/Sky.cs#L165) |
| `AtmosphereEnd` / Atmosphere End | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Sky.cs:166](../src/HS2PostProcessing/Modules/Sky.cs#L166) |
| `DaySky` / Day Sky | ColorParam | scene | candidate / color | ColorParam.Rgb(0x4A86C8) | Conditional | [Sky.cs:167](../src/HS2PostProcessing/Modules/Sky.cs#L167) |
| `DayAtmosphere` / Day Atmosphere | ColorParam | scene | candidate / color | ColorParam.Rgb(0xA9C8E8) | Conditional | [Sky.cs:168](../src/HS2PostProcessing/Modules/Sky.cs#L168) |
| `DayRange` / Day Range | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:169](../src/HS2PostProcessing/Modules/Sky.cs#L169) |
| `SunsetSky` / Sunset Sky | ColorParam | scene | candidate / color | ColorParam.Rgb(0xF08A4B) | Conditional | [Sky.cs:170](../src/HS2PostProcessing/Modules/Sky.cs#L170) |
| `SunsetRange` / Sunset Range | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:171](../src/HS2PostProcessing/Modules/Sky.cs#L171) |
| `NightSky` / Night Sky | ColorParam | scene | candidate / color | ColorParam.Rgb(0x0B1020) | Conditional | [Sky.cs:172](../src/HS2PostProcessing/Modules/Sky.cs#L172) |
| `NightAtmosphere` / Night Atmosphere | ColorParam | scene | candidate / color | ColorParam.Rgb(0x1C2440) | Conditional | [Sky.cs:173](../src/HS2PostProcessing/Modules/Sky.cs#L173) |
| `NightRange` / Night Range | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:174](../src/HS2PostProcessing/Modules/Sky.cs#L174) |
| `CloudsDensitySkyEdge` / Density at Edge | FloatParam | scene | candidate / linear | 0.5f; 0f … 1.5f | Conditional | [Sky.cs:175](../src/HS2PostProcessing/Modules/Sky.cs#L175) |
| `CloudsDensity` / Density | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:176](../src/HS2PostProcessing/Modules/Sky.cs#L176) |
| `CloudsThickness` / Thickness | FloatParam | scene | candidate / linear | 0.1f; 0.0001f … 0.3f | Conditional | [Sky.cs:177](../src/HS2PostProcessing/Modules/Sky.cs#L177) |
| `DomeCurved` / Dome Curve | FloatParam | scene | candidate / linear | 0f; -2f … 2f | Conditional | [Sky.cs:178](../src/HS2PostProcessing/Modules/Sky.cs#L178) |
| `CloudsScale` / Scale | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Sky.cs:179](../src/HS2PostProcessing/Modules/Sky.cs#L179) |
| `DetailScale01` / Detail Scale 1 | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:180](../src/HS2PostProcessing/Modules/Sky.cs#L180) |
| `DetailScale02` / Detail Scale 2 | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:181](../src/HS2PostProcessing/Modules/Sky.cs#L181) |
| `DetailScale03` / Detail Scale 3 | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Conditional | [Sky.cs:182](../src/HS2PostProcessing/Modules/Sky.cs#L182) |
| `SunLightPower` / Sun Light Power | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Sky.cs:183](../src/HS2PostProcessing/Modules/Sky.cs#L183) |
| `DayTransmissionColor` / Transmission Colour | ColorParam | scene | candidate / color | ColorParam.Rgb(0xFFFFFF) | Conditional | [Sky.cs:184](../src/HS2PostProcessing/Modules/Sky.cs#L184) |
| `DayCloudsTransmission` / Transmission | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Sky.cs:185](../src/HS2PostProcessing/Modules/Sky.cs#L185) |
| `AmbientLight` / Ambient Light | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Sky.cs:186](../src/HS2PostProcessing/Modules/Sky.cs#L186) |
| `CloudsBrightness` / Brightness | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:187](../src/HS2PostProcessing/Modules/Sky.cs#L187) |
| `CloudsContract` / Contrast | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Sky.cs:188](../src/HS2PostProcessing/Modules/Sky.cs#L188) |
| `MoonLight` / Moon Light | ColorParam | scene | candidate / color | ColorParam.Rgb(0xC8D4FF) | Conditional | [Sky.cs:189](../src/HS2PostProcessing/Modules/Sky.cs#L189) |
| `MoonLightPower` / Moon Light Power | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Conditional | [Sky.cs:190](../src/HS2PostProcessing/Modules/Sky.cs#L190) |
| `NightTransmissionColor` / Transmission Colour | ColorParam | scene | candidate / color | ColorParam.Rgb(0x8090B0) | Conditional | [Sky.cs:191](../src/HS2PostProcessing/Modules/Sky.cs#L191) |
| `NightCloudsTransmission` / Transmission | FloatParam | scene | candidate / linear | 1f; 0f … 5f | Conditional | [Sky.cs:192](../src/HS2PostProcessing/Modules/Sky.cs#L192) |
| `NightAmbientLight` / Ambient Light | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Conditional | [Sky.cs:193](../src/HS2PostProcessing/Modules/Sky.cs#L193) |
| `NightCloudsBrightness` / Brightness | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Conditional | [Sky.cs:194](../src/HS2PostProcessing/Modules/Sky.cs#L194) |
| `NightCloudsContract` / Contrast | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Conditional | [Sky.cs:195](../src/HS2PostProcessing/Modules/Sky.cs#L195) |
| `CloudsShadowWeight` / Shadow Weight | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced, Conditional | [Sky.cs:196](../src/HS2PostProcessing/Modules/Sky.cs#L196) |
| `SunZOffset` / Sun Z Offset | FloatParam | scene | candidate / linear | 0f; -0.5f … 0.5f | Advanced, Conditional | [Sky.cs:197](../src/HS2PostProcessing/Modules/Sky.cs#L197) |
| `CloudsPan` / Pan | VectorParam | scene | candidate / vector | Vector2.zero | Conditional | [Sky.cs:198](../src/HS2PostProcessing/Modules/Sky.cs#L198) |
| `CloudsRotation` / Rotation | FloatParam | scene | candidate / linear | 0f; 0f … 7f | Conditional | [Sky.cs:199](../src/HS2PostProcessing/Modules/Sky.cs#L199) |
| `TimeScale` / Time Scale | FloatParam | scene | candidate / linear | 0.01f; 0f … 0.05f | Conditional | [Sky.cs:200](../src/HS2PostProcessing/Modules/Sky.cs#L200) |
| `DistortionTime` / Distortion Time | FloatParam | scene | candidate / linear | 0.01f; 0f … 0.05f | Conditional | [Sky.cs:201](../src/HS2PostProcessing/Modules/Sky.cs#L201) |
| `StarScale` / Star Scale | FloatParam | scene | candidate / linear | 0.25f; 0f … 0.5f | Conditional | [Sky.cs:202](../src/HS2PostProcessing/Modules/Sky.cs#L202) |
| `StarRotate` / Star Rotation | FloatParam | scene | candidate / linear | 0f; -7f … 7f | Conditional | [Sky.cs:203](../src/HS2PostProcessing/Modules/Sky.cs#L203) |
| `MoonScale` / Moon Scale | FloatParam | scene | candidate / linear | 10f; 1f … 40f | Conditional | [Sky.cs:204](../src/HS2PostProcessing/Modules/Sky.cs#L204) |
| `MoonPosition` / Moon Position | VectorParam | scene | candidate / vector | new Vector3(0f, 0.5f, 1f) | Conditional | [Sky.cs:205](../src/HS2PostProcessing/Modules/Sky.cs#L205) |
| `FogColor` / Fog Colour | ColorParam | scene | candidate / color | ColorParam.Rgb(0xB8C4D0) | Conditional | [Sky.cs:206](../src/HS2PostProcessing/Modules/Sky.cs#L206) |
| `FogLevel` / Fog Level | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Conditional | [Sky.cs:207](../src/HS2PostProcessing/Modules/Sky.cs#L207) |
| `GroundColor` / Ground Colour | ColorParam | scene | candidate / color | ColorParam.Rgb(0x4B4A48) | Conditional | [Sky.cs:208](../src/HS2PostProcessing/Modules/Sky.cs#L208) |
| `GroundLevel` / Ground Level | FloatParam | scene | candidate / linear | 0f; -0.5f … 0.85f | Conditional | [Sky.cs:209](../src/HS2PostProcessing/Modules/Sky.cs#L209) |

## Spot Lights (`SpotLights`) — 34

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Name` / Name | TextParam | object | exclude / custom-text | — | Conditional | [Lights.cs:267](../src/HS2PostProcessing/Modules/Lights.cs#L267) |
| `Color` / Color | ColorParam | object | candidate / color | Color.white | Normal | [Lights.cs:269](../src/HS2PostProcessing/Modules/Lights.cs#L269) |
| `Intensity` / Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:276](../src/HS2PostProcessing/Modules/Lights.cs#L276) |
| `Indirect` / Indirect Multiplier | FloatParam | object | candidate / linear | 1f; 0f … 1000f | Normal | [Lights.cs:277](../src/HS2PostProcessing/Modules/Lights.cs#L277) |
| `FollowCamera` / Follow Camera | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:286](../src/HS2PostProcessing/Modules/Lights.cs#L286) |
| `Pitch` / Vertical Rotation | FloatParam | object | candidate / linear | 0f; -90f … 90f | Conditional | [Lights.cs:287](../src/HS2PostProcessing/Modules/Lights.cs#L287) |
| `Yaw` / Horizontal Rotation | FloatParam | object | candidate / linear | 0f; -179.9f … 180f | Conditional | [Lights.cs:288](../src/HS2PostProcessing/Modules/Lights.cs#L288) |
| `Range` / Range | FloatParam | object | candidate / linear | 10f; 0.1f … 500f | Conditional | [Lights.cs:292](../src/HS2PostProcessing/Modules/Lights.cs#L292) |
| `SpotAngle` / Spot Angle | FloatParam | object | candidate / linear | 30f; 1f … 179f | Conditional | [Lights.cs:294](../src/HS2PostProcessing/Modules/Lights.cs#L294) |
| `Shadows` / Shadow Type | ChoiceParam<LightShadows> | object | candidate / step | LightShadows.Soft | Normal | [Lights.cs:297](../src/HS2PostProcessing/Modules/Lights.cs#L297) |
| `ShadowStrength` / Strength | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:300](../src/HS2PostProcessing/Modules/Lights.cs#L300) |
| `ShadowBias` / Bias | FloatParam | object | candidate / linear | 0.05f; 0f … 2f | Conditional | [Lights.cs:301](../src/HS2PostProcessing/Modules/Lights.cs#L301) |
| `ShadowNormalBias` / Normal Bias | FloatParam | object | candidate / linear | 0.4f; 0f … 3f | Conditional | [Lights.cs:302](../src/HS2PostProcessing/Modules/Lights.cs#L302) |
| `ShadowNearPlane` / Near Plane | FloatParam | object | candidate / linear | 0.2f; 0f … 10f | Conditional | [Lights.cs:303](../src/HS2PostProcessing/Modules/Lights.cs#L303) |
| `ShadowResolution` / Resolution | ChoiceParam<Resolution> | object | candidate / step | Resolution.Default | Conditional | [Lights.cs:304](../src/HS2PostProcessing/Modules/Lights.cs#L304) |
| `Cookie` / Cookie | FileParam | object | adapter / asset-step | — | Conditional | [Lights.cs:308](../src/HS2PostProcessing/Modules/Lights.cs#L308) |
| `Volumetric` / Volumetric | BoolParam | object | candidate / step | false | Normal | [Lights.cs:313](../src/HS2PostProcessing/Modules/Lights.cs#L313) |
| `VolSamples` / Samples | FloatParam | object | candidate / linear | 16f; 1f … 32f | Conditional | [Lights.cs:315](../src/HS2PostProcessing/Modules/Lights.cs#L315) |
| `VolScattering` / Scattering | FloatParam | object | candidate / linear | 0.1f; 0f … 3f | Conditional | [Lights.cs:316](../src/HS2PostProcessing/Modules/Lights.cs#L316) |
| `VolExtinction` / Extinction | FloatParam | object | candidate / linear | 0f; 0f … 0.1f | Conditional | [Lights.cs:317](../src/HS2PostProcessing/Modules/Lights.cs#L317) |
| `VolMieG` / Anisotropy | FloatParam | object | candidate / linear | 0.1f; 0f … 0.999f | Conditional | [Lights.cs:318](../src/HS2PostProcessing/Modules/Lights.cs#L318) |
| `VolHeightFog` / Height Fog | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:319](../src/HS2PostProcessing/Modules/Lights.cs#L319) |
| `VolHeightScale` / Height Scale | FloatParam | object | candidate / linear | 0.1f; 0f … 0.5f | Conditional | [Lights.cs:320](../src/HS2PostProcessing/Modules/Lights.cs#L320) |
| `VolGroundLevel` / Ground Level | FloatParam | object | candidate / linear | 0f; -100f … 100f | Conditional | [Lights.cs:321](../src/HS2PostProcessing/Modules/Lights.cs#L321) |
| `VolNoise` / Noise | BoolParam | object | candidate / step | false | Conditional | [Lights.cs:322](../src/HS2PostProcessing/Modules/Lights.cs#L322) |
| `VolNoiseScale` / Noise Scale | FloatParam | object | candidate / linear | 0.015f; 0f … 0.2f | Conditional | [Lights.cs:323](../src/HS2PostProcessing/Modules/Lights.cs#L323) |
| `VolNoiseIntensity` / Noise Intensity | FloatParam | object | candidate / linear | 1f; 0f … 1f | Conditional | [Lights.cs:324](../src/HS2PostProcessing/Modules/Lights.cs#L324) |
| `VolNoiseOffset` / Noise Offset | FloatParam | object | candidate / linear | 0.3f; 0f … 1f | Conditional | [Lights.cs:325](../src/HS2PostProcessing/Modules/Lights.cs#L325) |
| `VolNoiseVelocity` / Noise Velocity | VectorParam | object | candidate / vector | new Vector3(3f, 3f, 0f) | Conditional | [Lights.cs:326](../src/HS2PostProcessing/Modules/Lights.cs#L326) |
| `VolSkyExtinction` / Sky Extinction | FloatParam | object | candidate / linear | 0f; 0f … 1f | Advanced, Conditional | [Lights.cs:327](../src/HS2PostProcessing/Modules/Lights.cs#L327) |
| `VolRayLength` / Max Ray Length | FloatParam | object | candidate / linear | 400f; 0f … 1000f | Advanced, Conditional | [Lights.cs:328](../src/HS2PostProcessing/Modules/Lights.cs#L328) |
| `RenderMode` / Render Mode | ChoiceParam<LightRenderMode> | object | candidate / step | LightRenderMode.Auto | Advanced | [Lights.cs:330](../src/HS2PostProcessing/Modules/Lights.cs#L330) |
| `CullingMask` / Culling Mask | MaskParam | object | candidate / step | -1 | Advanced | [Lights.cs:333](../src/HS2PostProcessing/Modules/Lights.cs#L333) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## Sun Flare (`SunFlares`) — 33

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Normal | [Bloom.cs:415](../src/HS2PostProcessing/Modules/Bloom.cs#L415) |
| `Tint` / Tint | ColorParam | scene | candidate / color | Color.white | Normal | [Bloom.cs:416](../src/HS2PostProcessing/Modules/Bloom.cs#L416) |
| `SunIntensity` / Sun Glow | FloatParam | scene | candidate / linear | 0.1f; 0f … 1f | Normal | [Bloom.cs:417](../src/HS2PostProcessing/Modules/Bloom.cs#L417) |
| `DiskSize` / Disk Size | FloatParam | scene | candidate / linear | 0.05f; 0f … 1f | Normal | [Bloom.cs:418](../src/HS2PostProcessing/Modules/Bloom.cs#L418) |
| `DiffractionIntensity` / Rays | FloatParam | scene | candidate / linear | 3.5f; 0f … 10f | Normal | [Bloom.cs:419](../src/HS2PostProcessing/Modules/Bloom.cs#L419) |
| `DiffractionThreshold` / Ray Threshold | FloatParam | scene | candidate / linear | 0.13f; 0f … 1f | Advanced | [Bloom.cs:420](../src/HS2PostProcessing/Modules/Bloom.cs#L420) |
| `SolarWindSpeed` / Shimmer | FloatParam | scene | candidate / linear | 0.01f; 0f … 1f | Advanced | [Bloom.cs:421](../src/HS2PostProcessing/Modules/Bloom.cs#L421) |
| `RotationDeadZone` / Dead Zone | BoolParam | scene | candidate / step | false | Advanced | [Bloom.cs:422](../src/HS2PostProcessing/Modules/Bloom.cs#L422) |
| `Downsampling` / Downsampling | FloatParam | scene | candidate / linear | 1f; 1f … 5f | Advanced | [Bloom.cs:423](../src/HS2PostProcessing/Modules/Bloom.cs#L423) |
| `Ray1Length` / Rays 1 Length | FloatParam | scene | candidate / linear | rays[0][0]; 0f … 0.2f | Advanced | [Bloom.cs:428](../src/HS2PostProcessing/Modules/Bloom.cs#L428) |
| `Ray2Length` / Rays 2 Length | FloatParam | scene | candidate / linear | rays[1][0]; 0f … 0.2f | Advanced | [Bloom.cs:428](../src/HS2PostProcessing/Modules/Bloom.cs#L428) |
| `Ray1Streaks` / Rays 1 Count | FloatParam | scene | candidate / linear | rays[0][1]; 2f … 30f | Advanced | [Bloom.cs:429](../src/HS2PostProcessing/Modules/Bloom.cs#L429) |
| `Ray2Streaks` / Rays 2 Count | FloatParam | scene | candidate / linear | rays[1][1]; 2f … 30f | Advanced | [Bloom.cs:429](../src/HS2PostProcessing/Modules/Bloom.cs#L429) |
| `Ray1Spread` / Rays 1 Spread | FloatParam | scene | candidate / linear | rays[0][2]; 0f … 0.1f | Advanced | [Bloom.cs:430](../src/HS2PostProcessing/Modules/Bloom.cs#L430) |
| `Ray2Spread` / Rays 2 Spread | FloatParam | scene | candidate / linear | rays[1][2]; 0f … 0.1f | Advanced | [Bloom.cs:430](../src/HS2PostProcessing/Modules/Bloom.cs#L430) |
| `Ray1Angle` / Rays 1 Angle | FloatParam | scene | candidate / linear | rays[0][3]; 0f … 2f * Mathf.PI | Advanced | [Bloom.cs:431](../src/HS2PostProcessing/Modules/Bloom.cs#L431) |
| `Ray2Angle` / Rays 2 Angle | FloatParam | scene | candidate / linear | rays[1][3]; 0f … 2f * Mathf.PI | Advanced | [Bloom.cs:431](../src/HS2PostProcessing/Modules/Bloom.cs#L431) |
| `Ghost1Size` / Ghost 1 Size | FloatParam | scene | candidate / linear | ghosts[0][0]; 0f … 1f | Advanced | [Bloom.cs:437](../src/HS2PostProcessing/Modules/Bloom.cs#L437) |
| `Ghost2Size` / Ghost 2 Size | FloatParam | scene | candidate / linear | ghosts[1][0]; 0f … 1f | Advanced | [Bloom.cs:437](../src/HS2PostProcessing/Modules/Bloom.cs#L437) |
| `Ghost3Size` / Ghost 3 Size | FloatParam | scene | candidate / linear | ghosts[2][0]; 0f … 1f | Advanced | [Bloom.cs:437](../src/HS2PostProcessing/Modules/Bloom.cs#L437) |
| `Ghost4Size` / Ghost 4 Size | FloatParam | scene | candidate / linear | ghosts[3][0]; 0f … 1f | Advanced | [Bloom.cs:437](../src/HS2PostProcessing/Modules/Bloom.cs#L437) |
| `Ghost1Offset` / Ghost 1 Offset | FloatParam | scene | candidate / linear | ghosts[0][1]; -3f … 3f | Advanced | [Bloom.cs:438](../src/HS2PostProcessing/Modules/Bloom.cs#L438) |
| `Ghost2Offset` / Ghost 2 Offset | FloatParam | scene | candidate / linear | ghosts[1][1]; -3f … 3f | Advanced | [Bloom.cs:438](../src/HS2PostProcessing/Modules/Bloom.cs#L438) |
| `Ghost3Offset` / Ghost 3 Offset | FloatParam | scene | candidate / linear | ghosts[2][1]; -3f … 3f | Advanced | [Bloom.cs:438](../src/HS2PostProcessing/Modules/Bloom.cs#L438) |
| `Ghost4Offset` / Ghost 4 Offset | FloatParam | scene | candidate / linear | ghosts[3][1]; -3f … 3f | Advanced | [Bloom.cs:438](../src/HS2PostProcessing/Modules/Bloom.cs#L438) |
| `Ghost1Brightness` / Ghost 1 Bright | FloatParam | scene | candidate / linear | ghosts[0][2]; 0f … 1f | Advanced | [Bloom.cs:439](../src/HS2PostProcessing/Modules/Bloom.cs#L439) |
| `Ghost2Brightness` / Ghost 2 Bright | FloatParam | scene | candidate / linear | ghosts[1][2]; 0f … 1f | Advanced | [Bloom.cs:439](../src/HS2PostProcessing/Modules/Bloom.cs#L439) |
| `Ghost3Brightness` / Ghost 3 Bright | FloatParam | scene | candidate / linear | ghosts[2][2]; 0f … 1f | Advanced | [Bloom.cs:439](../src/HS2PostProcessing/Modules/Bloom.cs#L439) |
| `Ghost4Brightness` / Ghost 4 Bright | FloatParam | scene | candidate / linear | ghosts[3][2]; 0f … 1f | Advanced | [Bloom.cs:439](../src/HS2PostProcessing/Modules/Bloom.cs#L439) |
| `HaloOffset` / Halo Offset | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Advanced | [Bloom.cs:441](../src/HS2PostProcessing/Modules/Bloom.cs#L441) |
| `HaloAmplitude` / Halo Width | FloatParam | scene | candidate / linear | 30f; 0f … 50f | Advanced | [Bloom.cs:442](../src/HS2PostProcessing/Modules/Bloom.cs#L442) |
| `HaloIntensity` / Halo Bright | FloatParam | scene | candidate / linear | 0.2f; 0f … 1f | Advanced | [Bloom.cs:443](../src/HS2PostProcessing/Modules/Bloom.cs#L443) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Bloom.cs:414](../src/HS2PostProcessing/Modules/Bloom.cs#L414) |

## Sun Shafts (`SunShafts`) — 12

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Source` / Source | ChoiceParam<Source> | scene | candidate / step | Source.Sun | Normal | [Effects.cs:146](../src/HS2PostProcessing/Modules/Effects.cs#L146) |
| `Position` / Position | VectorParam | scene | candidate / vector | Vector3.zero | Conditional | [Effects.cs:148](../src/HS2PostProcessing/Modules/Effects.cs#L148) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 1.15f; 0f … 10f | Normal | [Effects.cs:149](../src/HS2PostProcessing/Modules/Effects.cs#L149) |
| `Color` / Color | ColorParam | scene | candidate / color | Color.white | Normal | [Effects.cs:150](../src/HS2PostProcessing/Modules/Effects.cs#L150) |
| `Threshold` / Threshold | ColorParam | scene | candidate / color | new Color(0.87f, 0.74f, 0.65f) | Normal | [Effects.cs:151](../src/HS2PostProcessing/Modules/Effects.cs#L151) |
| `Range` / Length | FloatParam | scene | candidate / linear | 2.5f; 0f … 10f | Normal | [Effects.cs:152](../src/HS2PostProcessing/Modules/Effects.cs#L152) |
| `MaxRadius` / Radius | FloatParam | scene | candidate / linear | 0.75f; 0.1f … 1f | Normal | [Effects.cs:153](../src/HS2PostProcessing/Modules/Effects.cs#L153) |
| `RangeIterations` / Quality | FloatParam | scene | candidate / linear | 2f; 1f … 4f | Advanced | [Effects.cs:154](../src/HS2PostProcessing/Modules/Effects.cs#L154) |
| `BlendMode` / Blend | ChoiceParam<Blend> | scene | candidate / step | Blend.Screen | Advanced | [Effects.cs:155](../src/HS2PostProcessing/Modules/Effects.cs#L155) |
| `Blend` / Mix | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced | [Effects.cs:156](../src/HS2PostProcessing/Modules/Effects.cs#L156) |
| `UseDepthTexture` / Use Depth Texture | BoolParam | scene | candidate / step | true | Advanced | [Effects.cs:157](../src/HS2PostProcessing/Modules/Effects.cs#L157) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Effects.cs:145](../src/HS2PostProcessing/Modules/Effects.cs#L145) |

## Tilt Shift (`TiltShift`) — 10

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Offset` / Band Position | FloatParam | scene | candidate / linear | 0f; -1f … 1f | Normal | [Stylize.cs:27](../src/HS2PostProcessing/Modules/Stylize.cs#L27) |
| `Area` / Band Size | FloatParam | scene | candidate / linear | 1f; 0f … 20f | Normal | [Stylize.cs:28](../src/HS2PostProcessing/Modules/Stylize.cs#L28) |
| `Spread` / Spread | FloatParam | scene | candidate / linear | 1f; 0f … 20f | Normal | [Stylize.cs:29](../src/HS2PostProcessing/Modules/Stylize.cs#L29) |
| `Radius` / Blur | FloatParam | scene | candidate / linear | 1f; 0f … 2f | Normal | [Stylize.cs:30](../src/HS2PostProcessing/Modules/Stylize.cs#L30) |
| `Samples` / Samples | FloatParam | scene | candidate / linear | 32f; 8f … 256f | Normal | [Stylize.cs:31](../src/HS2PostProcessing/Modules/Stylize.cs#L31) |
| `Preview` / Show Band | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:32](../src/HS2PostProcessing/Modules/Stylize.cs#L32) |
| `Distortion` / Distortion | BoolParam | scene | candidate / step | true | Advanced | [Stylize.cs:33](../src/HS2PostProcessing/Modules/Stylize.cs#L33) |
| `CubicDistortion` / Cubic | FloatParam | scene | candidate / linear | 5f; 0f … 20f | Advanced, Conditional | [Stylize.cs:34](../src/HS2PostProcessing/Modules/Stylize.cs#L34) |
| `DistortionScale` / Scale | FloatParam | scene | candidate / linear | 1f; 0.01f … 2f | Advanced, Conditional | [Stylize.cs:35](../src/HS2PostProcessing/Modules/Stylize.cs#L35) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Stylize.cs:26](../src/HS2PostProcessing/Modules/Stylize.cs#L26) |

## Underwater (`Underwater`) — 14

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `EnableDeepwaterLighting` / Deep Water Lighting | BoolParam | scene | candidate / step | false | Normal | [Underwater.cs:30](../src/HS2PostProcessing/Modules/Underwater.cs#L30) |
| `DefaultWaterSurfacePosition` / Surface Height | FloatParam | scene | candidate / linear | 0f; -100f … 100f | Normal | [Underwater.cs:31](../src/HS2PostProcessing/Modules/Underwater.cs#L31) |
| `DirectionalLightingFadeRange` / Light Fade Range | FloatParam | scene | candidate / linear | 64f; 0f … 256f | Normal | [Underwater.cs:32](../src/HS2PostProcessing/Modules/Underwater.cs#L32) |
| `FogLightingFadeRange` / Fog Fade Range | FloatParam | scene | candidate / linear | 64f; 0f … 256f | Normal | [Underwater.cs:33](../src/HS2PostProcessing/Modules/Underwater.cs#L33) |
| `EnableAdvancedDeferredFog` / Advanced Deferred Fog | BoolParam | scene | candidate / step | false | Advanced | [Underwater.cs:34](../src/HS2PostProcessing/Modules/Underwater.cs#L34) |
| `FogDepthShift` / Fog Depth Shift | FloatParam | scene | candidate / linear | 1f; 0f … 10f | Advanced, Conditional | [Underwater.cs:35](../src/HS2PostProcessing/Modules/Underwater.cs#L35) |
| `FogEdgeBlending` / Fog Edge Blending | FloatParam | scene | candidate / linear | 0.125f; 0f … 1f | Advanced, Conditional | [Underwater.cs:36](../src/HS2PostProcessing/Modules/Underwater.cs#L36) |
| `Blur` / Blur | BoolParam | scene | candidate / step | false | Normal | [Underwater.cs:38](../src/HS2PostProcessing/Modules/Underwater.cs#L38) |
| `BlurSpread` / Spread | FloatParam | scene | candidate / linear | 0.6f; 0f … 3f | Conditional | [Underwater.cs:39](../src/HS2PostProcessing/Modules/Underwater.cs#L39) |
| `BlurDownSample` / Downsample | FloatParam | scene | candidate / linear | 4f; 1f … 8f | Conditional | [Underwater.cs:40](../src/HS2PostProcessing/Modules/Underwater.cs#L40) |
| `BlurIterations` / Iterations | FloatParam | scene | candidate / linear | 4f; 1f … 8f | Conditional | [Underwater.cs:41](../src/HS2PostProcessing/Modules/Underwater.cs#L41) |
| `VolumeTrigger` / Volume Trigger | BoolParam | scene | candidate / step | false | Normal | [Underwater.cs:43](../src/HS2PostProcessing/Modules/Underwater.cs#L43) |
| `ConnectSun` / Use the Sun | BoolParam | scene | candidate / step | false | Normal | [Underwater.cs:44](../src/HS2PostProcessing/Modules/Underwater.cs#L44) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Underwater.cs:29](../src/HS2PostProcessing/Modules/Underwater.cs#L29) |

## Vignette (`Vignette`) — 10

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Mode` / Mode | ChoiceParam<HS2PostProcessing.Rendering.VignetteMode> | scene | candidate / step | HS2PostProcessing.Rendering.VignetteMode.Classic | Advanced | [Vignette.cs:24](../src/HS2PostProcessing/Modules/Vignette.cs#L24) |
| `Intensity` / Intensity | FloatParam | scene | candidate / linear | 0.3f; 0f … 1f | Normal | [Vignette.cs:27](../src/HS2PostProcessing/Modules/Vignette.cs#L27) |
| `Smoothness` / Smoothness | FloatParam | scene | candidate / linear | 0.2f; 0.01f … 1f | Normal | [Vignette.cs:28](../src/HS2PostProcessing/Modules/Vignette.cs#L28) |
| `Roundness` / Roundness | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Normal | [Vignette.cs:29](../src/HS2PostProcessing/Modules/Vignette.cs#L29) |
| `Color` / Color | ColorParam | scene | candidate / color | Color.black | Advanced | [Vignette.cs:30](../src/HS2PostProcessing/Modules/Vignette.cs#L30) |
| `Rounded` / Rounded | BoolParam | scene | candidate / step | false | Advanced | [Vignette.cs:31](../src/HS2PostProcessing/Modules/Vignette.cs#L31) |
| `CenterX` / Center X | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced | [Vignette.cs:32](../src/HS2PostProcessing/Modules/Vignette.cs#L32) |
| `CenterY` / Center Y | FloatParam | scene | candidate / linear | 0.5f; 0f … 1f | Advanced | [Vignette.cs:33](../src/HS2PostProcessing/Modules/Vignette.cs#L33) |
| `Opacity` / Opacity | FloatParam | scene | candidate / linear | 1f; 0f … 1f | Advanced, Conditional | [Vignette.cs:34](../src/HS2PostProcessing/Modules/Vignette.cs#L34) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [Vignette.cs:21](../src/HS2PostProcessing/Modules/Vignette.cs#L21) |

## Volumetric Lights (`VolumetricLights`) — 4

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Resolution` / Resolution | ChoiceParam<VolumetricLightRenderer.VolumetricResolution> | scene | candidate / step | VolumetricLightRenderer.VolumetricResolution.Half | Normal | [VolumetricLights.cs:31](../src/HS2PostProcessing/Modules/VolumetricLights.cs#L31) |
| `BilateralBlur` / Bilateral Blur | BoolParam | scene | candidate / step | true | Normal | [VolumetricLights.cs:34](../src/HS2PostProcessing/Modules/VolumetricLights.cs#L34) |
| `Visualize` / Show Light Only | BoolParam | scene | candidate / step | false | Advanced | [VolumetricLights.cs:35](../src/HS2PostProcessing/Modules/VolumetricLights.cs#L35) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [VolumetricLights.cs:30](../src/HS2PostProcessing/Modules/VolumetricLights.cs#L30) |

## Volumetric Lights 2 (`VolumetricLights2`) — 13

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Downscaling` / Downscaling | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Normal | [VolumetricLights2.cs:37](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L37) |
| `BlurPasses` / Blur Passes | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [VolumetricLights2.cs:38](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L38) |
| `BlurDownscaling` / Blur Downscaling | FloatParam | scene | candidate / linear | 1f; 1f … 4f | Normal | [VolumetricLights2.cs:39](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L39) |
| `BlurSpread` / Blur Spread | FloatParam | scene | candidate / linear | 1f; 0.1f … 4f | Normal | [VolumetricLights2.cs:40](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L40) |
| `Brightness` / Brightness | FloatParam | scene | candidate / linear | 1f; 0f … 4f | Normal | [VolumetricLights2.cs:41](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L41) |
| `DitherStrength` / Dither | FloatParam | scene | candidate / linear | 0f; 0f … 0.2f | Normal | [VolumetricLights2.cs:42](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L42) |
| `BlendMode` / Blend Mode | ChoiceParam<BlendMode> | scene | candidate / step | BlendMode.Additive | Advanced | [VolumetricLights2.cs:43](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L43) |
| `BeforeTransparents` / Before Transparents | BoolParam | scene | candidate / step | false | Advanced | [VolumetricLights2.cs:45](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L45) |
| `BlurHDR` / HDR Blur | BoolParam | scene | candidate / step | true | Advanced | [VolumetricLights2.cs:46](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L46) |
| `BlurEdgePreserve` / Edge Preserving Blur | BoolParam | scene | candidate / step | false | Advanced | [VolumetricLights2.cs:47](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L47) |
| `BlurEdgeDepthThreshold` / Edge Threshold | FloatParam | scene | candidate / linear | 0.001f; 0f … 0.01f | Advanced, Conditional | [VolumetricLights2.cs:48](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L48) |
| `Glass` / Glass | TextParam | scene | adapter / custom-text | — | Conditional | [VolumetricLights2.cs:50](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L50) |
| `Enabled` / Enabled | BoolParam | scene | candidate / step | false | Normal | [VolumetricLights2.cs:36](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L36) |

## Volumes (VL2) (`VolumetricVolumes`) — 61

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `BeamColor` / Beam Colour | ColorParam | object | candidate / color | Color.white | Conditional | [VolumetricLights2.cs:233](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L233) |
| `BeamIntensity` / Beam Intensity | FloatParam | object | candidate / linear | 1f; 0f … 8f | Conditional | [VolumetricLights2.cs:234](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L234) |
| `UseCustomSize` / Custom Size | BoolParam | object | candidate / step | false | Normal | [VolumetricLights2.cs:239](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L239) |
| `MediumAlbedo` / Medium Colour | ColorParam | object | candidate / color | Color.white | Normal | [VolumetricLights2.cs:242](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L242) |
| `AttenuationMode` / Attenuation | ChoiceParam<AttenuationMode> | object | candidate / step | AttenuationMode.Simple | Advanced | [VolumetricLights2.cs:249](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L249) |
| `UseNoise` / Noise | BoolParam | object | candidate / step | true | Normal | [VolumetricLights2.cs:256](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L256) |
| `WindDirection` / Wind | VectorParam | object | candidate / vector | new Vector3(0.03f, 0.02f, 0f) | Conditional | [VolumetricLights2.cs:260](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L260) |
| `EnableShadows` / Shadows | BoolParam | object | candidate / step | false | Normal | [VolumetricLights2.cs:262](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L262) |
| `ShadowColor` / Colour | ColorParam | object | candidate / color | Color.black | Conditional | [VolumetricLights2.cs:265](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L265) |
| `ShadowResolution` / Resolution | ChoiceParam<ShadowResolution> | object | candidate / step | ShadowResolution._256 | Conditional | [VolumetricLights2.cs:266](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L266) |
| `ShadowBakeInterval` / Bake | ChoiceParam<ShadowBakeInterval> | object | candidate / step | ShadowBakeInterval.OnStart | Conditional | [VolumetricLights2.cs:269](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L269) |
| `ShadowBakeMode` / Bake Mode | ChoiceParam<ShadowBakeMode> | object | candidate / step | ShadowBakeMode.HalfSphere | Advanced, Conditional | [VolumetricLights2.cs:271](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L271) |
| `ShadowOrientation` / Orientation | ChoiceParam<ShadowOrientation> | object | candidate / step | ShadowOrientation.ToCamera | Advanced, Conditional | [VolumetricLights2.cs:274](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L274) |
| `ShadowDirection` / Direction | VectorParam | object | candidate / vector | Vector3.down | Advanced, Conditional | [VolumetricLights2.cs:276](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L276) |
| `ShadowCullingMask` / Shadow Layers | MaskParam | object | candidate / step | ~2 | Advanced, Conditional | [VolumetricLights2.cs:278](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L278) |
| `ShadowOptimizeShadowCasters` / Optimize Casters | BoolParam | object | candidate / step | true | Advanced, Conditional | [VolumetricLights2.cs:279](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L279) |
| `ShadowTranslucency` / Coloured Glass | BoolParam | object | candidate / step | false | Conditional | [VolumetricLights2.cs:280](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L280) |
| `EnableDustParticles` / Dust Particles | BoolParam | object | candidate / step | false | Normal | [VolumetricLights2.cs:284](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L284) |
| `DustPrewarm` / Prewarm | BoolParam | object | candidate / step | true | Advanced, Conditional | [VolumetricLights2.cs:290](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L290) |
| `BlendMode` / Blend Mode | ChoiceParam<BlendMode> | object | candidate / step | BlendMode.Additive | Advanced | [VolumetricLights2.cs:292](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L292) |
| `RaymarchPreset` / Raymarch Preset | ChoiceParam<RaymarchPresets> | object | candidate / step | RaymarchPresets.UserDefined | Advanced | [VolumetricLights2.cs:294](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L294) |
| `UseBlueNoise` / Blue Noise | BoolParam | object | candidate / step | false | Advanced | [VolumetricLights2.cs:302](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L302) |
| `AnimatedBlueNoise` / Animated Blue Noise | BoolParam | object | candidate / step | true | Advanced | [VolumetricLights2.cs:303](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L303) |
| `AlwaysOn` / Always On | BoolParam | object | candidate / step | false | Advanced | [VolumetricLights2.cs:304](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L304) |
| `CastDirectLight` / Cast Direct Light | BoolParam | object | candidate / step | false | Advanced | [VolumetricLights2.cs:305](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L305) |
| `DirectLightBlendMode` / Direct Blend | ChoiceParam<DirectLightBlendMode> | object | candidate / step | DirectLightBlendMode.Additive | Advanced, Conditional | [VolumetricLights2.cs:309](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L309) |
| `AreaWidth` / Shaft Width | FloatParam | object | candidate / linear | 1f; 0.1f … 40f | Conditional | [VolumetricLights2.cs:235](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L235) |
| `AreaHeight` / Shaft Height | FloatParam | object | candidate / linear | 1f; 0.1f … 40f | Conditional | [VolumetricLights2.cs:236](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L236) |
| `CustomRange` / Length | FloatParam | object | candidate / linear | 1f; 0.001f … 100f | Conditional | [VolumetricLights2.cs:237](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L237) |
| `FrustumAngle` / Spread | FloatParam | object | candidate / linear | 0f; 0f … 80f | Normal | [VolumetricLights2.cs:238](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L238) |
| `Density` / Density | FloatParam | object | candidate / linear | 0.2f; 0f … 5f | Normal | [VolumetricLights2.cs:241](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L241) |
| `Brightness` / Brightness | FloatParam | object | candidate / linear | 1f; 0f … 8f | Normal | [VolumetricLights2.cs:243](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L243) |
| `DiffusionIntensity` / DiffusionIntensity | FloatParam | object | candidate / linear | 0f; 0f … 4f | Normal | [VolumetricLights2.cs:244](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L244) |
| `Penumbra` / Edge Softness | FloatParam | object | candidate / linear | 0.5f; 0.002f … 1f | Normal | [VolumetricLights2.cs:245](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L245) |
| `RangeFallOff` / Range Falloff | FloatParam | object | candidate / linear | 1f; 0f … 4f | Normal | [VolumetricLights2.cs:246](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L246) |
| `NearClipDistance` / Near Clip | FloatParam | object | candidate / linear | 0f; 0f … 10f | Normal | [VolumetricLights2.cs:247](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L247) |
| `TipRadius` / Tip Radius | FloatParam | object | candidate / linear | 0f; 0f … 5f | Normal | [VolumetricLights2.cs:248](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L248) |
| `AttenCoefConstant` / Constant | FloatParam | object | candidate / linear | 1f; 0.0001f … 4f | Advanced, Conditional | [VolumetricLights2.cs:252](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L252) |
| `AttenCoefLinear` / Linear | FloatParam | object | candidate / linear | 2f; 0f … 8f | Advanced, Conditional | [VolumetricLights2.cs:253](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L253) |
| `AttenCoefQuadratic` / Quadratic | FloatParam | object | candidate / linear | 1f; 0f … 8f | Advanced, Conditional | [VolumetricLights2.cs:254](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L254) |
| `NoiseStrength` / Strength | FloatParam | object | candidate / linear | 1f; 0f … 3f | Conditional | [VolumetricLights2.cs:257](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L257) |
| `NoiseScale` / Scale | FloatParam | object | candidate / linear | 5f; 0.1f … 30f | Conditional | [VolumetricLights2.cs:258](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L258) |
| `NoiseFinalMultiplier` / Multiplier | FloatParam | object | candidate / linear | 1f; 0f … 4f | Conditional | [VolumetricLights2.cs:259](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L259) |
| `ShadowIntensity` / Intensity | FloatParam | object | candidate / linear | 0.7f; 0f … 1f | Conditional | [VolumetricLights2.cs:264](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L264) |
| `ShadowNearDistance` / Near Distance | FloatParam | object | candidate / linear | 0.1f; 0f … 10f | Advanced, Conditional | [VolumetricLights2.cs:277](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L277) |
| `ShadowTranslucencyIntensity` / Glass Intensity | FloatParam | object | candidate / linear | 1f; 0f … 4f | Conditional | [VolumetricLights2.cs:281](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L281) |
| `ShadowTranslucencyBlend` / Glass Blend | FloatParam | object | candidate / linear | 0.5f; 0f … 1f | Conditional | [VolumetricLights2.cs:282](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L282) |
| `DustBrightness` / Brightness | FloatParam | object | candidate / linear | 0.6f; 0f … 4f | Conditional | [VolumetricLights2.cs:285](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L285) |
| `DustMinSize` / Min Size | FloatParam | object | candidate / linear | 0.01f; 0f … 0.5f | Conditional | [VolumetricLights2.cs:286](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L286) |
| `DustMaxSize` / Max Size | FloatParam | object | candidate / linear | 0.02f; 0f … 0.5f | Conditional | [VolumetricLights2.cs:287](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L287) |
| `DustWindSpeed` / Wind Speed | FloatParam | object | candidate / linear | 1f; 0f … 10f | Conditional | [VolumetricLights2.cs:288](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L288) |
| `DustDistanceAttenuation` / Distance Fade | FloatParam | object | candidate / linear | 10f; 0f … 100f | Conditional | [VolumetricLights2.cs:289](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L289) |
| `RaymarchQuality` / Quality | FloatParam | object | candidate / linear | 8f; 1f … 256f | Advanced | [VolumetricLights2.cs:297](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L297) |
| `RaymarchMinStep` / Min Step | FloatParam | object | candidate / linear | 0.1f; 0.1f … 8f | Advanced | [VolumetricLights2.cs:298](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L298) |
| `RaymarchMaxSteps` / Max Steps | FloatParam | object | candidate / linear | 200f; 1f … 512f | Advanced | [VolumetricLights2.cs:299](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L299) |
| `Jittering` / Jittering | FloatParam | object | candidate / linear | 0.5f; 0f … 8f | Advanced | [VolumetricLights2.cs:300](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L300) |
| `Dithering` / Dithering | FloatParam | object | candidate / linear | 1f; 0f … 4f | Advanced | [VolumetricLights2.cs:301](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L301) |
| `DirectLightMultiplier` / Direct Multiplier | FloatParam | object | candidate / linear | 1f; 0f … 4f | Advanced, Conditional | [VolumetricLights2.cs:306](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L306) |
| `DirectLightSmoothSamples` / Direct Samples | FloatParam | object | candidate / linear | 8f; 1f … 32f | Advanced, Conditional | [VolumetricLights2.cs:307](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L307) |
| `DirectLightSmoothRadius` / Direct Radius | FloatParam | object | candidate / linear | 4f; 0f … 8f | Advanced, Conditional | [VolumetricLights2.cs:308](../src/HS2PostProcessing/Modules/VolumetricLights2.cs#L308) |
| `On` / Object enabled | ObjectModule.GetOn/SetOn | object | candidate / step | — | Normal | [ObjectModule.cs:165](../src/HS2PostProcessing/Core/ObjectModule.cs#L165) |

## Window (`Window`) — 15

| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |
|---|---|---|---|---|---|---|
| `Language` / Language | ChoiceParam<Lang.Language> | scene | exclude / step | Lang.Language.Auto | Normal | [WindowSettings.cs:50](../src/HS2PostProcessing/Modules/WindowSettings.cs#L50) |
| `UiScale` / UI Scale | FloatParam | scene | exclude / linear | 1f; 0.5f … 3f | Normal | [WindowSettings.cs:56](../src/HS2PostProcessing/Modules/WindowSettings.cs#L56) |
| `Width` / Width | FloatParam | scene | exclude / linear | 760f; 700f … 1400f | Normal | [WindowSettings.cs:58](../src/HS2PostProcessing/Modules/WindowSettings.cs#L58) |
| `ClassicWidth` / Classic Width | FloatParam | scene | exclude / linear | 500f; 360f … 1400f | Normal | [WindowSettings.cs:60](../src/HS2PostProcessing/Modules/WindowSettings.cs#L60) |
| `ColorControls` / Color Controls | ChoiceParam<ColorControlStyle> | scene | exclude / step | ColorControlStyle.Wheels | Advanced | [WindowSettings.cs:62](../src/HS2PostProcessing/Modules/WindowSettings.cs#L62) |
| `Height` / Height | FloatParam | scene | exclude / linear | 640f; 360f … 1400f | Normal | [WindowSettings.cs:66](../src/HS2PostProcessing/Modules/WindowSettings.cs#L66) |
| `PixelPerfect` / Pixel Perfect | BoolParam | scene | exclude / step | true | Advanced | [WindowSettings.cs:68](../src/HS2PostProcessing/Modules/WindowSettings.cs#L68) |
| `Animations` / Animations | BoolParam | scene | exclude / step | true | Normal | [WindowSettings.cs:70](../src/HS2PostProcessing/Modules/WindowSettings.cs#L70) |
| `SubTabStyle` / Sub-tabs | ChoiceParam<SubTabStyle> | scene | exclude / step | SubTabStyle.Side | Normal | [WindowSettings.cs:72](../src/HS2PostProcessing/Modules/WindowSettings.cs#L72) |
| `TuckSubTabs` / Tuck Sub-tabs Away | BoolParam | scene | exclude / step | false | Conditional | [WindowSettings.cs:75](../src/HS2PostProcessing/Modules/WindowSettings.cs#L75) |
| `Opacity` / Background Opacity | FloatParam | scene | exclude / linear | 1f; 0.3f … 1f | Normal | [WindowSettings.cs:79](../src/HS2PostProcessing/Modules/WindowSettings.cs#L79) |
| `Theme` / Theme | ChoiceParam<Theme> | scene | exclude / step | Theme.Amber | Normal | [WindowSettings.cs:81](../src/HS2PostProcessing/Modules/WindowSettings.cs#L81) |
| `Accent` / Accent | ColorParam | scene | exclude / color | ColorParam.Rgb(Palettes[0][1]) | Normal | [WindowSettings.cs:85](../src/HS2PostProcessing/Modules/WindowSettings.cs#L85) |
| `Background` / Background | ColorParam | scene | exclude / color | ColorParam.Rgb(Palettes[0][0]) | Normal | [WindowSettings.cs:86](../src/HS2PostProcessing/Modules/WindowSettings.cs#L86) |
| `Text` / Text | ColorParam | scene | exclude / color | ColorParam.Rgb(Palettes[0][2]) | Normal | [WindowSettings.cs:87](../src/HS2PostProcessing/Modules/WindowSettings.cs#L87) |

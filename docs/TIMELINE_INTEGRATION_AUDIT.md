# Timeline cho stable — kiểm kê và kế hoạch độ phủ

Ngày rà: 2026-11-03. Nguồn: checkout `D:/Code/HS2PostProcessing-stable` và
`E:/Code/Graphics-full/Shared/TimelinePostProcessingCompatibility.cs`.
Cập nhật 2026-11-04: đã triển khai bridge và nút T; xem [TIMELINE_USAGE.md](TIMELINE_USAGE.md). Phần dưới giữ các tiêu chí rà thiết kế; chưa đo playback trong Studio.
Tên thư mục stable hiện checkout nhánh `urp-port`; báo cáo áp dụng cho nội dung thư mục hiện tại.

## Kết quả kiểm kê

Đã đọc 60 lớp module, mở rộng thành 62 instance (Lights có Directional, Point, Spot),
bao gồm hai module Aura tùy chọn, Decals chỉ có trên HS2, cấu hình UI và capture.
1.091 vị trí khai báo sau khi mở rộng helper; mở rộng thêm các vòng lặp hữu hạn và
trạng thái `On` riêng của object cho ra **1.203 mục có định danh module/key duy nhất**.

| Quyết định dự kiến | Số mục | Ý nghĩa |
|---|---:|---|
| Candidate | 1.145 | Dự kiến bao phủ; còn phải kiểm chứng adapter, thứ tự áp dụng và playback |
| Adapter riêng | 22 | 8 curves, 5 file/texture paths, 3 LUT/look/spectrum selectors, 1 object-name reference, 5 text/path lists |
| Alias | 1 | `Sky.AmbientIntensity` dùng đích gốc `Ambient.Intensity` |
| Loại có lý do | 35 | 15 UI preferences, 16 capture preferences, 3 tên đèn, 1 chọn kênh mixer của UI |

Như vậy mục tiêu danh mục là **1.167 loại đích không trùng** trước khi nhân theo số
object trong scene. Đây không phải số track đã hoạt động. Trong toàn bộ 1.203 mục có
194 mục phạm vi object, 339 khai báo Advanced và 577 mục được đánh dấu conditional.
Conditional là cờ tĩnh từ khai báo/constructor/sky kind, không phải kết quả chạy mọi
predicate trong game; nó không được dùng để loại đích khỏi Timeline.

| Tab nguồn | Tổng mục kiểm kê, kể cả mục loại/alias |
|---|---:|
| Post Processing | 308 |
| Lights | 251 |
| Environment | 250 |
| Global Illumination | 143 |
| Reflections | 114 |
| SSS | 52 |
| Anti-Aliasing | 37 |
| Settings | 33 |
| Screenshot | 16 |

Danh sách từng key, nhãn, kiểu, scope, cách nội suy dự kiến, mặc định, min/max và
dòng nguồn ở [TIMELINE_PARAMETER_CATALOG.md](TIMELINE_PARAMETER_CATALOG.md).
Options enum/list, biểu thức điều kiện, khai báo nguyên văn và ghi chú từng mục nằm
trong [timeline-parameter-catalog.json](timeline-parameter-catalog.json).
Phạm vi là các giá trị được module stable khai báo/lưu; không tính mọi biến nội bộ
shader/renderer thành tham số người dùng hoặc tự thêm lại giá trị chỉ có ở Graphics-full.

## Những nhóm đã mở rộng để tránh bỏ sót

- Sky: 93 mục, gồm một alias; đọc cả Ground, Procedural, TwoColors, FourColors,
  Hemisphere và AIO. Bốn bộ `Color1..4`, `Direction1..4`, `Exponent1..4` là đích riêng.
- Color Grading: 62 mục; đủ 8 curves và 9 ô `MixerRedRed`…`MixerBlueBlue`.
  `MixerChannel` chỉ chọn phần UI đang xem, không phải giá trị màu để animate.
- Bloom: 41 mục; đủ `Weight0..5` và `Boost0..5`, không phụ thuộc Per-Layer có đang mở.
- Sun Flares: 33 mục; đủ 2 nhóm ray × 4 giá trị, 4 ghost × 3 giá trị và halo.
- Volumetric Volumes 2: 61 mục tính cả On từng volume; không gộp với renderer VL2.
- Radiant GI: 51; SEGI: 41; Rain: 49; Anti-Aliasing: 37.
- Directional/Point/Spot được tách đúng điều kiện constructor: Sun chỉ Directional,
  Range chỉ Point/Spot, SpotAngle chỉ Spot, Cookie chỉ Point/Spot; Pitch/Yaw và
  FollowCamera chỉ Directional/Spot.
- `ObjectModule.On` không nằm trong `Module.AllParams()`: bổ sung 6 loại đích On cho
  3 loại light, AuraLights, ReflectionProbes và VolumetricVolumes.
- Diagnostic/debug/preview vẫn có trong kiểm kê, ghi chú để đưa vào nhóm tùy chọn,
  không âm thầm bỏ vì không phải tham số đẹp hình thường dùng.

## Đối chiếu cơ chế Graphics-full

Đọc trực tiếp `BuildTargets` (dòng 606), `AddProfileTargets` (882),
`AddPlainFieldTargets` (963), `IsSupportedValueType` (1459) và nút T trong
`Shared/Inspector/GUIUtility.cs` (31–60) của bản full được cung cấp.

1. Bộ cũ có danh sách manager cố định: Focus, GTAO, Amplify Occlusion, Stochastic SSR,
   Shiny SSRR, Film Grain, Global Fog, Frost FX, Volumetric Lights Renderer và bốn
   nhóm LuxWater. Ngoài ra có camera depth texture, một số AA/mode/texture targets,
   cùng các lớp `PostProcessEffectSettings` tìm được trong PostProcessingSettings.
2. Không có đường đăng ký riêng cho sky shader settings, light/probe từng object,
   Aura, Rainy, SEGI/Radiant manager hay VL2 per-volume trong `BuildTargets` này.
   Không coi đây là phép so sánh key 1:1 đã hoàn tất: profile được phản chiếu động,
   nhiều tính năng đã đổi tên/gộp trong stable và một số track có thể do plugin khác cung cấp.
3. Kiểu phản chiếu chung chỉ nhận float, int, bool, Color, Vector2/3/4 và enum.
   Curve, string/path, object reference không tự được đăng ký. Texture có một số
   đường đặc biệt (lens dirt/LUT/spectral/frost), không phải mọi texture.
4. `FindInspectorTarget` dò label + group + section + alias. Có đăng ký một target
   chưa chắc đã có nút T đúng cho mọi hàng UI. `ShouldShow` còn giới hạn vào target
   đang chọn. Đây là hai lớp độ phủ cần kiểm tra riêng.
5. Stable chưa có lớp tích hợp Timeline tương đương; không nên mang nguyên danh
   sách thiếu của full sang rồi coi đó là toàn bộ tham số stable.

Không công bố một con số “full thiếu X key”: cần snapshot registry thực tế và map
ngữ nghĩa cũ→mới để xác nhận con số đó. Danh mục stable đã có đủ các key được tìm thấy
trong phạm vi module hiện tại để làm baseline kiểm tra độ phủ.

## Quy tắc triển khai đề xuất

### Định danh và đăng ký

- Đăng ký theo `Module.Id + Param.Key`; tách nhãn hiển thị khỏi ID lưu scene.
  Tên mới GTRO vẫn dùng ID module `GTAO`. Đổi ngôn ngữ, tab hoặc bố cục không đổi track.
- Object target thêm khóa object ổn định (`Studio object key` hoặc khóa map/volume
  mà stable dùng), có cơ chế remap khi import/copy. Không lưu index danh sách hay tên đèn.
- Đăng ký từ mô hình dữ liệu một lần khi đủ dependency, không từ việc vẽ UI.
  Include Enabled, Advanced, các chế độ khác và object On; alias chỉ có một đích gốc.
- Factory/registry tự động phải có danh sách loại trừ và adapter rõ ràng. Tham số mới
  chưa có policy cần được báo ra, không silently skip.

### Nội suy và ràng buộc

- Float: dùng giá trị số trực tiếp, clamp min/max; factor do curve của Timeline cung cấp.
  `Format = "0"` chỉ là định dạng UI, **không chứng minh đích là integer**: khoảng cách,
  góc và số sample cùng dùng định dạng này. Kiểm tra chỗ Apply/FieldBinding đích.
- Int thực, bool, enum, mask, mode: step/hold; không nội suy index enum hoặc bitmask.
- Color: giữ float RGB, tránh đường preset hex làm giảm độ chính xác. ColorParam stable
  ép alpha=1; không quảng cáo kênh alpha mà module không hỗ trợ.
- Vector: hỗ trợ toàn vector và có thể tách component nhưng không tạo hai writer tranh
  cùng một giá trị. Pitch/yaw/rotation cần policy vòng góc rõ ràng, kể cả quay quá một vòng.
- Curves: phiên bản đầu step toàn đường cong. Morph mượt cần thống nhất cách lấy mẫu
  khi hai key khác số điểm; không tự ghép theo index.
- File/LUT/cubemap/cookie: giữ tên/path ổn định, preload và cache; chỉ đổi ở ranh giới key,
  không tải file/AssetBundle lại mỗi frame. Object reference phải resolve/remap riêng.
- Những tổ hợp như near/far clip, min/max size và các engine GI loại trừ nhau phải được
  áp dụng theo batch, có validation; không phụ thuộc thứ tự các track vô tình được duyệt.
- Đổi độ phân giải, engine, số buffer/sample và history reset cần kiểm tra chi phí.
  Có thể nằm trong nhóm kỹ thuật/step, không hứa kéo mượt mọi setting chất lượng.

### Apply, selection và hiệu năng

- Không dùng `Param.Changed` đơn độc để nhận diện người dùng vừa chạm gì: sự kiện đó
  cũng phát khi load preset, reset, capture override, Pull từ object hoặc playback.
  UI gửi `UserInteraction` riêng; playback có cờ nguồn cập nhật riêng.
- `ObjectModule.Apply` hiện Push vào **Selected**. Track object phải có API đọc/ghi
  theo khóa đích, không đổi Selected tạm rồi để UI/callback ghi đè.
- Dừng Pull ghi đè dữ liệu đang do Timeline điều khiển. Sau khi đánh giá các track,
  gom Dirty và Apply tối đa một lần/module/frame; không refresh toàn danh sách Timeline
  khi chỉ chạy animation hoặc khi một float đổi giá trị.
- Cache target/adapters và object resolution; không quét reflection, LINQ toàn registry,
  rebuild UI hoặc I/O mỗi frame. UI chỉ refresh phần đang xem khi cần.
- Đặt ownership/thứ tự với game camera, Auto Exposure, DOF Target/Auto và preset load.
  Ví dụ FocusDistance chỉ có hiệu lực trong Manual; target vẫn tồn tại khi UI ẩn.
- Khi dừng playback phải chốt policy giữ giá trị cuối hay restore giá trị trước play.
  Không để tắt DOF tạm thời khi setup trở thành track hoặc bị ghi vào scene.

### Tương thích dữ liệu cũ

Đọc các ID/model cũ (`postFloat`, `postInt`, `postBool`, `postColor`, vector models,
`post.*`, `profile.*`, `settings.*`) và xác định cách parameter được serialize thực tế
trước khi viết migration. Dùng GraphicsImport làm tài liệu map ngữ nghĩa, không coi nó
là bộ chuyển Timeline sẵn có: hiện nó đọc preset/scene Graphics, không track XML.
Không đổi owner/ID cũ hoặc hứa scene Timeline cũ hoạt động khi chưa có fixture thực tế.

## Tiêu chí kiểm tra trước khi đưa vào DLL

1. Coverage: mỗi dòng không loại/alias có adapter hoặc lý do chờ; đăng ký không phụ
   thuộc mở UI/tab. Toàn bộ các vòng lặp và object On phải có trong snapshot registry.
2. Round-trip: lưu/load key, seek tiến/lùi, scrub ngoài đoạn key, bool/enum/mask step,
   float/color không mất độ chính xác; curve/asset không nhầm index.
3. Object: track của đèn A vẫn điều khiển A khi chọn B; xóa A không lỗi; copy/import
   remap đúng; đèn map và area volume có identity riêng.
4. Modes: đổi Manual/Target, shader sky, AA engine và GI engine không làm mất track;
   target không áp dụng được báo trạng thái, không bind sang nhãn tương tự.
5. Performance: đo cùng scene khi đóng/mở Graphics/AA tab và khi có 1/10/100 track;
   kiểm tra allocations, số lần Apply/history reset và frame time, không chỉ FPS trung bình.
6. Optional: thiếu Aura, file cubemap/LUT hoặc object phải báo missing target/asset,
   không crash và không tự trỏ sang mục khác.

## Cách tái tạo và giới hạn

[Công cụ kiểm kê](../tools/timeline-inventory/README.md) dùng Roslyn đọc cấu trúc C#,
không khởi tạo module trong Unity và không chạm vào Studio đang chạy. Parser kiểm tra
không còn chỗ tạo Param ngoài constructor/factory chưa được rà; bộ mở rộng từ chối
loop/key/type chưa biết và ID trùng. Các min/max/default giữ nguyên biểu thức nguồn,
có thể chứa hằng số/biến; chưa gọi đó là giá trị runtime đã resolve.

Đã chọn phương án T cạnh giá trị và build DLL có bridge. Không tự chuyển các track Graphics-full cũ. Chưa thay DLL vào game hoặc xác nhận playback trong Studio.

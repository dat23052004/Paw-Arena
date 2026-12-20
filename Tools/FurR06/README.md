# Paw Arena · R06 Fur

Bộ 40 skin dùng chung mesh PlayableLegs và rig R06. Mở Assets/_Project/ScriptableObjects/Inventory/CatSkins/CatSkinLibrary.asset để xem danh sách chính thức. Các asset nâng cấp từ bản xem trước vẫn giữ đường dẫn VideoPreview/Fur và GUID cũ. Tám mẫu để dành đã được bỏ khỏi catalog đang dùng.

## Dữ liệu thiết kế

- Skins.txt liệt kê ID rút gọn, bậc 0–4, màu nền, bóng, mảng phụ và điểm nhấn theo thứ tự. Giữ nguyên thứ tự dòng vì các công thức trong CoatBake.cs dùng chỉ số này.
- CoatBake.cs tạo texture từ vị trí 3D nội suy trên tam giác UV của chất liệu thân mèo, chừa viền 18 pixel ở 2048. Có thể xuất riêng một số mẫu bằng cách truyền ID rút gọn làm tham số.
- Render.py tạo các khối phụ kiện và ảnh Blender trước, sau trên bản export trung tính. Mythic dùng blend shape trong Unity nên tư thế động có thể khác ảnh tĩnh.
- Texture game ở Assets/_Project/Textures/Characters/Cat/R06/Fur. Icon ở thư mục Icons. Material và mesh phụ nằm dưới Materials và Models cùng đường dẫn con Characters/Cat/R06/Fur. Mỗi coat có một địa chỉ paw-arena/r06/fur_<id>/coat.
- Mở khóa thử trong Editor qua Unlock For Testing trên từng CatSkinDefinition. Giá, cách sở hữu và tỉ lệ trứng cho bản phát hành độc lập với chế độ thử.

## Tái xuất phần hình

Chạy trong PowerShell ở thư mục gốc project. Các lệnh chỉ xuất vào UserSettings/FurR06, chưa ghi đè asset game. Phiên bản đã dùng là Blender 5.1.2 và .NET Framework trên Windows.

```powershell
$blender = 'E:/Program Files/Blender Foundation/Blender 5.1/blender.exe'
$model = 'Blender/Characters/Character_PawArena_UnityExport.blend'
New-Item -ItemType Directory -Force UserSettings/FurR06/Bake,UserSettings/FurR06/Icons
Copy-Item Tools/FurR06/Skins.txt UserSettings/FurR06/
& $blender -b --factory-startup --disable-autoexec $model --python-exit-code 1 -P Tools/FurR06/Surface.py
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /optimize+ /r:System.Drawing.dll /out:UserSettings/FurR06/CoatBake.exe Tools/FurR06/CoatBake.cs
Push-Location UserSettings/FurR06
try { & ./CoatBake.exe } finally { Pop-Location }
& $blender -b --factory-startup --disable-autoexec $model --python-exit-code 1 -P Tools/FurR06/Render.py --
```

Khi chỉ đổi màu, so sánh kết quả trong Bake và Icons rồi thay đúng PNG cùng tên, giữ .meta. Ảnh đuôi _back dùng cho duyệt hình. File .bin là dữ liệu trung gian cho phụ kiện, không phải nội dung runtime. Các Mesh Unity đã lưu bind pose, trọng số và blend shape. Nếu đổi khối phụ kiện, cần xuất lại Mesh và bảng màu trong Unity.

## Xuất chi tiết 3D

Cả 40 mẫu dùng chung material M_Fur_Trim và bảng màu FurSwatches. Mỗi mẫu có một mesh chi tiết gắn trên 22 xương của R06. Các cụm lông, tròng mắt và phụ kiện đều nằm trong mesh này. Chỉ ba mẫu Mythic có thêm các blend shape FurIdle, FurOrbit và FurAction.

1. Chạy đủ các lệnh trên trong bản sao dự án. Cần tạo đủ 40 file .bin để các chỉ số màu khớp với bảng màu.
2. Chép PNG từ Bake và ảnh chính diện từ Icons vào thư mục texture tương ứng, giữ nguyên .meta. Chép Tools/FurR06/UpgradeFur40.cs vào Assets/Editor trong bản sao.
3. Chạy Unity với -batchmode -force-d3d11 -quit -executeMethod UpgradeFur40.Run trên bản sao. Công cụ cập nhật mesh, bảng màu và liên kết CatSkinDefinition. Kiểm tra Library/FurCreatedV2.txt và 80 góc nhìn trong Library/FurScreens trước khi đồng bộ asset đã duyệt. Giữ GUID cho các asset hiện có.
4. Thư viện đối chiếu hiện tại ở References/Fur_R06/Sculpt/Unity_Fur_40.html. Số tam giác phụ của từng skin nằm trong MeshCounts.txt cùng thư mục.

## Họa tiết theo khớp

Bản mới nằm ở References/Fur_R06/Form/Unity_Fur_40.html. Compare.png và Unity_High.png dùng cùng ánh sáng Main với bản Soft. MeshCounts.txt ghi riêng phần hình học bổ sung, chưa cộng mesh PlayableLegs.

- Markings và Regalia trong CoatBake.cs mô tả mảng màu ở mặt trước, sau và các chi. Tham số t tăng dần từ đầu cẳng tay, đầu cẳng chân hoặc gốc đuôi đến chóp. Tham số q là khoảng cách ngang chuẩn hóa. Đối chiếu section và welt trong Render.py khi thay đổi các mốc.
- Render.py đánh dấu các chi tiết ôm sát bằng @arm, @leg và @tail. UpgradeFur40.cs lấy trọng số từ bốn đỉnh gần nhất trên phần cơ thể tương ứng của PlayableLegs. Sau khi gộp và chuẩn hóa, mỗi đỉnh giữ tối đa bốn xương. Phần này chỉ chạy khi tạo asset trong Editor.
- Giữ riêng ba blend shape của Mythic. Kiểm tra cả tư thế gập chi và đuôi trước khi cập nhật asset. Các mặt nắp nhiều cạnh trong Blender được chia tam giác khi ghi .bin.

## Bề mặt và ánh sáng Main

- CoatBake.cs làm mềm mép họa tiết sau khi tạo viền UV. Lớp màu dùng hai lượt lọc, lớp phát sáng dùng một lượt để giữ chi tiết nhỏ.
- Material lông mặc định có Metallic 0 và Smoothness 0.25. Các giá trị Smoothness riêng là 0.39 cho Porcelain, 0.34 cho Hologram, 0.46 cho Crystal, 0.43 cho Geode và 0.61 cho Gold. Gold dùng Metallic 0.46. Material phụ kiện M_Fur_Trim dùng Metallic 0.09 và Smoothness 0.35.
- Khi tạo lại material có bản đồ phát sáng, giữ từ khóa _EMISSION và cờ BakedEmissive để URP duy trì hiệu ứng khi import.
- Camera Main bật SMAA High. MainCameraProfile đặt ưu tiên -10 để loại bỏ hiệu ứng hậu kỳ mặc định của SampleSceneProfile trong Main. Volume riêng của Cauldron có ưu tiên 100.
- Xem ảnh của lần chỉnh bề mặt trước trong References/Fur_R06/Soft/Unity_Fur_40.html. Ảnh Surface.png so sánh riêng thay đổi của material và texture trước khi cân đèn.

## Kiểm tra

Dùng Edit Mode, MainPlayableTests.R06FursKeepFaceSkeletonAndPhysicsWhenSwapping để thử cả Player và Bot. Ninja phản hồi khi đấm trúng, Galaxy Emperor phản hồi lúc đáp sau nhảy, Cathulhu phản hồi khi bám đủ hai tay. Khi đóng gói bản phát hành cần build lại Addressables kèm material mới.

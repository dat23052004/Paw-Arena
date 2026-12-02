# Đề xuất cải tiến UI feeling — Paw Arena

## Mục tiêu chung

- Mọi thao tác phải có phản hồi trong 70–180 ms: hover, nhấn, chọn và đóng/mở.
- Chuyển vùng nội dung phải có chuyển động liên tục, không “teleport”.
- Chữ luôn đọc được trên cả nền sáng và tối bằng màu rõ, font đậm vừa đủ và viền tối thống nhất.
- Tận dụng prefab, sprite và `SelectionVisual` có sẵn; không tạo biến thể UI song song.

## Trạng thái đã áp dụng

- Shop: bấm tab Eggs/Bundles/Coins cuộn mượt tới section bằng easing `OutCubic`; mở Shop vẫn đặt đúng vị trí ban đầu ngay lập tức.
- Emote: ô đang hover bật sẵn `SelectionVisual`, phóng nhẹ bằng motion hiện có; click vẫn chọn và kích hoạt emote ngay.
- Typography: tăng viền tối của font UI chung và áp style đọc rõ cho Daily Quests, gồm cả panel dựng lúc runtime và prefab có sẵn.
- Font coverage: thêm fallback động có sẵn trong project cho ký tự tiếng Việt để Event/HUD không còn mất chữ.
- Button: giữ hiệu ứng press/release hiện tại, hover nhẹ và không làm thay đổi màu/sprite gốc của prefab.

## Đề xuất theo từng khu vực

### HUD và Daily Quests

- Giữ nội dung tĩnh, chỉ pulse rất nhẹ khi quest hoàn thành hoặc reward có thể claim.
- Dùng outline tối đồng nhất; tiêu đề xanh phải sáng hơn nền trời, timer hồng phải đủ tương phản.
- Khi claim thành công: row co nhẹ, phát highlight ngắn rồi mới ẩn để người chơi hiểu kết quả.

### Shop

- Tab đổi trạng thái ngay khi bấm, nội dung cuộn theo sau trong khoảng 0.35–0.45 giây.
- Khi người chơi tự cuộn, tab active tiếp tục bám section gần mép trên viewport.
- Nút mua chỉ dùng dữ liệu/prefab đã có; trạng thái disabled/sold-out đổi đúng object authored, không đổi màu tùy tiện.
- Purchase thành công nên có punch scale nhỏ ở card và cập nhật số dư sau khi feedback bắt đầu.

### Inventory

- Hover phóng 3–5%; click giữ viền trắng trên item được chọn.
- Danh sách giữ thứ tự rarity tăng dần và không đổi vị trí bất ngờ sau khi select/equip.
- Panel chi tiết có thể cross-fade icon/text 0.12–0.18 giây khi đổi item.

### Emote wheel

- Hover bật nền select ngay; click thực hiện action ngay, không cần click lần hai.
- Ô trống vẫn giữ layout nhưng không nhận click và không hiện nền select.
- Chuyển trang nên fade/scale nhẹ cả group thay vì từng icon để tránh cảm giác rối.

### Event, Pass và Bundles

- Dùng cùng nhịp mở panel, button press và text outline như Shop/Inventory.
- Countdown chỉ animate khi đổi đơn vị có ý nghĩa; không pulse mỗi frame.
- Claim/gift/sold-out phải giữ đúng hierarchy prefab và chỉ đổi state object đã được tác giả chuẩn bị.

### Settings

- Toggle phải đổi đồng thời vị trí nút, màu và chữ On/Off.
- Slider nên phản hồi bằng value label tức thời; chỉ phát feedback âm thanh theo bước, không theo từng pixel kéo.

## Quy chuẩn motion đề nghị

- Hover: 0.10–0.14 giây, `OutQuad`/`OutBack`, scale 1.03–1.06.
- Press: 0.06–0.08 giây, scale khoảng 0.96.
- Panel show: 0.18–0.24 giây; hide: 0.14–0.18 giây.
- Scroll tới section: 0.35–0.45 giây, `OutCubic`.
- Mọi tween UI dùng unscaled time, kill tween cũ trước khi tạo tween mới và cleanup khi object disable/destroy.

## Checklist kiểm thử

- Dùng chuột, gamepad và nhiều tỉ lệ màn hình; không mất focus hoặc tab active.
- Spam click/chuyển tab không tạo tween chồng, không giật về vị trí cũ.
- Hover Emote rồi chuyển trang/đóng cửa sổ không để SelectionVisual bị kẹt.
- Chữ kiểm tra trên nền trời sáng, nền panel tối và card rarity sáng.
- Play Mode không có `NullReferenceException`, `MissingReferenceException` hoặc listener bị đăng ký lặp.

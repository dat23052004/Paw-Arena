# Active Ragdoll — hướng dẫn tinh chỉnh

## Main hiện tại dùng R06 Playable

Mở `Main.unity` và chọn `Actors/Player/ActiveRagdoll` hoặc `Actors/CombatTarget/ActiveRagdoll`. Mỗi nhân vật có một `CharacterSimulation` điều khiển 15 Rigidbody và 14 khớp. `PlayableActor` trên đối tượng cha kết nối mô phỏng với điều khiển và combat. `ExperimentalPhysicsPresentation` cập nhật bộ xương hiển thị từ tư thế vật lý.

Ba asset dùng chung nằm trong `Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/`.

- `PlayableRig.asset` quy định cấu trúc thân, khối lượng và khớp. Thay đổi cấu trúc cần tạo lại prefab vật lý bằng công cụ R06.
- `PlayableMotion.asset` điều chỉnh giữ thăng bằng, bước chân và nhảy.
- `PlayableArms.asset` điều chỉnh tay và tương tác.

### Đọc cấu trúc vật lý trong Inspector

Ở `Player`, Rigidbody 1 kg tắt trọng lực và khóa xoay. Khi chạy, `PlayableActor` cho nó bám theo hông và chuyển thay đổi vận tốc từ gameplay sang cơ thể. Capsule Collider bật `Is Trigger` để phát hiện vùng chồng lấn. Bàn chân chịu lực từ sàn.

Trong `ActiveRagdoll/PhysicsBodies`, 15 phần cơ thể có tổng khối lượng 12 kg. Mỗi phần có một Rigidbody chịu trọng lực và một đối tượng con `Collider` mô tả bề mặt va chạm. Mỗi bàn chân dùng một Mesh Collider bật Convex, đáy phẳng và mép dưới bo theo bán kính 18 mm. Hai mesh `LeftFootSole` và `RightFootSole` nằm trong `Assets/_Project/Models/Characters/Cat/R06/`. Mỗi bên giữ nguyên kích thước ngoài, tâm và cao độ đáy của hộp cũ. `ExperimentalFootContact` báo mặt đỡ cho bộ điều khiển khi chân chạm sàn.

Trong `PlayableMotion`, `Ankle` điều chỉnh độ cứng, giảm chấn và trần mô-men cổ chân. `Ankle Shin Compensation` bù một phần tốc độ xoay của cẳng chân khi nhân vật còn điểm tựa để bàn chân ít bị kéo theo. Giá trị 0 tắt phần bù. Để so sánh, thử chạy thẳng, đổi A/D, đảo W/S rồi nhảy khi đang chạy. Quan sát cả bàn chân và độ nảy của hông sau khi chạm đất.

14 Configurable Joint nối các phần qua `Connected Body`. Chọn `LeftLowerLeg` để xem khớp gối nối với `LeftUpperLeg`. Hai điểm neo được giữ cùng vị trí. Gối chỉ xoay quanh trục bản lề, với biên độ gập vật lý 0–105°. Inspector của rig này hiển thị giới hạn X theo chiều ngược, từ -105° đến 0°. Khi chạy, `CharacterSimulation` cập nhật góc đích và lực dẫn động. Spring kéo về góc đích, Damper hãm dao động và Maximum Force giới hạn lực hoặc mô-men.

### Chuyển hướng và tiếp đất trong PlayableMotion

- Giữ `Use Continuous Gait` bật và `Restart Stride On Landing` tắt để tiếp tục nhịp bước đang dở. Khi tiếp đất, quỹ đạo còn lại bắt đầu từ vị trí thực của bàn chân.
- `Direction Change Acceleration` (20 m/s²) tăng gia tốc khi đang chạy trên mặt đất và đổi hướng ngang hoặc ngược hướng cũ. Nhịp bước tiếp tục khi vận tốc đi qua 0. Đặt bằng 0 để tắt hỗ trợ đổi hướng. `Move Acceleration` và `Reverse Acceleration` vẫn điều khiển lúc xuất phát và chạy lùi thông thường.
- `Standing Knee Degrees` đặt độ chùng gối khi nghỉ. `Rest Weight Shift Degrees` cho hai gối luân phiên chùng và duỗi nhẹ theo chu kỳ 3,6 giây. Đặt bằng 0 để tắt chuyển động này. Góc đo trên khớp còn phụ thuộc vào tải trọng.
- Khi đứng nghỉ, `Support Center Stiffness` kéo trọng tâm theo phương ngang về vùng tiếp xúc. `Motor Integral Gain` còn giúp bù trượt chậm so với mặt sàn. Lực bù khi nghỉ tối đa bằng 5% `Motor Force` và ngắt khi bắt đầu bước, nhảy hoặc chịu va chạm gây mất thăng bằng.
- `Stride Drive Seconds` làm mượt góc đích của khớp chân khi chạy, nhún, bật và đáp. Tăng quá cao sẽ làm chân phản ứng chậm. `Leg Smoothing Seconds` làm mượt phần hiển thị, với mức bù vị trí tối đa 7,98 mm so với tư thế vật lý đã nội suy.
- `Swing Steering` điều chỉnh mức thay đổi điểm đặt chân khi tăng tốc, hãm hoặc đảo hướng giữa bước. Tác dụng giảm dần khi bàn chân sắp chạm đất.
- `Landing Gait Seconds` chỉnh thời gian đưa lực vung chân và độ nâng chân trở lại sau khi chạm sàn. Giảm quá nhiều có thể làm chuyển động gắt hơn.
- Khi thử W/S và A/D, giữ hướng mới ngay lúc nhả hướng cũ. Vận tốc đi qua 0 khi đảo chiều, trong khi nhịp bước vẫn tiếp tục. Thử thêm nhảy giữa bước, đảo hướng trên không và nhảy lại ngay khi chạm đất.

### Chỉnh nhảy trong PlayableMotion

- `Takeoff Speed` là vận tốc bật mong muốn theo m/s. `Jump Impulse Cap` giới hạn tổng xung lực của cả 15 phần.
- `Jump Crouch Seconds` chỉnh thời gian nhún. `Jump Crouch Knee Degrees` và `Running Jump Crouch Knee Degrees` chỉnh góc gập mục tiêu khi đứng và chạy.
- `Jump Extension Fraction` chỉnh phần đầu của pha đi lên dành cho duỗi gối. Giá trị 0 bỏ pha duỗi riêng. `Jump Tuck Degrees` chỉnh mức co thêm gần đỉnh. `Moving Air Knee Degrees` đặt góc nền khi chuẩn bị chạm đất.
- `Air Leg Strength` bằng 1 giữ nguyên mức dẫn động cơ bản của chân khi ở trên không. Góc thực tế phụ thuộc tải, giới hạn khớp và thời gian đáp ứng.
- `Hip → Torque Cap` giới hạn mô-men khớp háng khi chuyển tư thế. Bộ giữ thăng bằng phân bổ dần tối đa 20% mô-men chống nghiêng sang thân trên khi hông nghiêng từ 3° đến 10°. Hông vẫn điều khiển hướng quay. Tổng mô-men giữ thăng bằng được giữ nguyên.

## Tham khảo hệ cũ

Các mục dưới đây mô tả `CatActiveRagdoll` trên prefab cũ. Player và bot trong Main hiện không dùng asset này.

`Assets/_Project/ScriptableObjects/Characters/CatActiveRagdollSettings.asset`

Nên chỉnh asset khi đã thoát Play Mode, mỗi lần thay đổi khoảng 10–20%, sau đó thử lại theo thứ tự: Idle → Run → Jump → Hit → Knockout. Các thay đổi trực tiếp trên ScriptableObject trong Play Mode có thể được Unity giữ lại.

Active Ragdoll chỉ điều khiển skeleton hiển thị. Rigidbody/capsule gốc vẫn quyết định di chuyển, damage, grab và ring-out, nên các thông số dưới đây không đổi luật gameplay.

Giữ `Animator > Update Mode` ở `Normal`. Cơ chế phục hồi pose mục tiêu chạy trước Animator mỗi frame; chuyển sang `Animate Physics` sẽ làm sai thứ tự lấy pose và có thể khiến ragdoll xẹp trở lại.

## Preset ổn định hiện tại

- Angular Spring: `180`
- Angular Damping: `28`
- Maximum Angular Acceleration: `520`
- Body Position Spring: `220`
- Body Position Damping: `32`
- Maximum Body Acceleration: `320`
- Pelvis Position Spring: `300`
- Pelvis Position Damping: `38`
- Maximum Pelvis Acceleration: `360`
- Pelvis Linear Limit: `0.08`
- Default Joint Limit: `28`
- Hit Strength: `0.45`
- Held Strength: `0.30`
- Knocked Out Strength: `0.025`
- Airborne Strength: `0.92`
- Impulse Multiplier: `0.12`

Đây là mốc an toàn để nhân vật tự đứng, theo kịp root khi chạy và tự hồi phục sau khi ragdoll.

## Tay theo animation, chỉ nắm tay có độ mềm vật lý (2026-11-05)

- Khi còn tỉnh: UpperArm và LowerArm giữ nguyên local pose của animation, đi theo ngực vật lý. Không có trọng lực hay lực khớp kéo chúng xuống. Proxy vật lý của 4 đoạn tay là kinematic, không collision và thả ràng buộc với ngực.
- Mỗi Hand có Rigidbody riêng nối vào wrist anchor kinematic, khóa dịch chuyển và chỉ cho xoay nhẹ. Khi hiển thị chỉ áp dụng góc lệch; cổ tay giữ vị trí gốc để không kéo giãn mesh.
- Hand Angular Limit: `12°`; Hand Spring: `160`; Hand Damping: `24`; Hand Mass: `0.12`. Thông số khớp nắm tay được tạo lúc vào Play; đổi rồi khởi động lại Play để kiểm tra.
- Khi KnockedOut: 4 đoạn tay trở lại ragdoll cũ, khởi tạo từ pose đang hiển thị. Hồi phục thì trả quyền điều khiển cho animation.
- Thân/chân giữ nguyên tuning nêu trên. Model, 6 clip và logic damage/grab/lift không thay đổi. Collider nắm tay vẫn chỉ thuộc lớp trình diễn, không thay hitbox combat.
- Giữ cơ chế LOD cũ: ngoài khoảng mô phỏng, tất cả về animation. Hiện có 14 joint/nhân vật nhưng chỉ 10 body động khi tỉnh, 14 khi knockout; chưa phải kết quả benchmark lobby 16 người.

Kiểm thử bằng `PawArena.Editor.CatCoreCombatCheck.Run`: giữ Grab 10 giây có chạy/đổi hướng, đo sai lệch vai/khuỷu và khe cổ tay, thử lực xoay nắm tay, Punch/Lift/Jump, knockout/hồi phục. Kết quả ở `Logs/HandOnlyRagdollValidation.json`. Các hướng dẫn lực cơ bên dưới áp dụng cho thân/chân, và cho tay khi knockout, không dùng để chỉnh độ mềm nắm tay.

## Nhóm Muscles

### Angular Spring

Lực xoay body về hướng của animation.

- Tăng: thân và tay chân bám animation chặt hơn, đứng dậy nhanh hơn.
- Giảm: mềm và lắc nhiều hơn.
- Quá cao: dễ rung hoặc giật ở joint.

### Angular Damping

Hãm vận tốc xoay.

- Tăng nếu tay chân rung hoặc xoay qua lại quanh target.
- Giảm nếu chuyển động quá chậm và nặng.
- Khi tăng Angular Spring, thường cũng cần tăng Angular Damping.

### Maximum Angular Acceleration

Giới hạn lực xoay cực đại. Chỉ tăng khi Spring đã đủ cao nhưng nhân vật vẫn hồi hướng quá chậm. Nếu thấy giật mạnh sau va chạm, giảm thông số này trước.

### Hit / Held / Knocked Out Strength

Hệ số nhân sức cơ theo trạng thái.

- Hit Strength thấp: phản ứng đòn đánh mềm và sâu hơn.
- Held Strength thấp: người bị giữ rũ hơn.
- Knocked Out Strength gần `0`: ragdoll gần như hoàn toàn mềm.
- Nếu nhân vật không đứng lại sau khi hết trạng thái, kiểm tra phase có trở về `Free` hay không trước khi tăng các giá trị này.

### Airborne Strength

Hệ số cơ khi đang trên không. Khoảng `0.8–0.9` giữ silhouette nhảy rõ. Giảm về `0.5–0.7` nếu muốn tay chân văng nhiều hơn khi nhảy.

## Nhóm Pose Position Tracking

Đây là nhóm quan trọng nhất để rig mèo không nằm xẹp. Các lực này kéo spine và limbs về vị trí animation bằng `AddForce`, không teleport bone.

### Body Position Spring

- Tăng nếu đầu/ngực vẫn tụt xuống hoặc body không theo kịp khi chạy.
- Giảm nếu muốn chuyển động mềm, có độ trễ kiểu Party Animals.
- Không nên đặt `0` với rig hiện tại; angular-only không đủ nâng chuỗi spine/chest.

### Body Position Damping

Hãm body khi đi qua vị trí target. Tăng nếu ngực, đầu hoặc tay rung quanh animation. Nếu body theo target quá chậm, giảm nhẹ Damping trước khi tăng Spring quá cao.

### Maximum Body Acceleration

Giới hạn lực kéo vị trí. Tăng nếu chạy nhanh làm đầu/tay bị bỏ lại quá xa. Giảm nếu va chạm bị triệt tiêu quá nhanh và ragdoll trông quá cứng.

## Nhóm Balance

### Pelvis Position Spring

Lực chính kéo hông theo gameplay capsule. Nếu cả cơ thể bị kéo lê phía sau root, tăng thông số này.

### Pelvis Position Damping

Hãm độ nảy của hông. Tăng nếu toàn thân nhún hoặc rung lên xuống. Giá trị quá cao làm hông phản ứng chậm.

### Maximum Pelvis Acceleration

Giới hạn lực hồi phục của hông. Tăng khi dash/chạy nhanh làm puppet không bắt kịp capsule.

### Pelvis Linear Limit

Khoảng cách tối đa giữa hông và gameplay anchor.

- `0.10–0.16`: ổn định, dễ đứng.
- `0.17–0.24`: mềm và lắc nhiều hơn.
- Trên `0.30`: dễ nằm xẹp hoặc bị kéo lê với rig hiện tại.

## Nhóm Bodies

### Default Joint Limit

Độ tự do xoay chung của joint.

- `30–40`: chân và thân ổn định.
- `41–55`: mềm hơn, dễ cuộn người hơn.
- Quá thấp: animation chạy bị cứng.
- Quá cao: đầu gối/spine dễ gập sai hướng.

### Body Mass

Khối lượng cơ sở trước multiplier theo bone. Muscle dùng `ForceMode.Acceleration`, nên Mass chủ yếu thay đổi cảm giác va chạm và tương tác với môi trường.

### Linear / Body Angular Damping

Drag vật lý nền. Chỉ tăng nhẹ nếu sau va chạm body còn trượt hoặc xoay quá lâu. Trước tiên nên chỉnh các Damping của muscle vì chúng kiểm soát target rõ hơn.

### Collider Radius Scale

Độ dày collider theo chiều dài bone. Thay đổi nhỏ khoảng `0.02`. Collider quá lớn làm tay/chân kê nhân vật khỏi sàn; quá nhỏ làm limb xuyên sàn.

### Impulse Multiplier

Tỉ lệ knockback gameplay được sao chép sang ragdoll hiển thị.

- `0.08–0.14`: phản ứng nhẹ.
- `0.15–0.22`: phản ứng rõ, phù hợp party game.
- Trên `0.25`: dễ làm body lật mạnh; cần tăng damping hoặc lực hồi phục.

## Quy trình chỉnh nhanh

### Nhân vật vẫn nằm hoặc ngực tụt

1. Tăng Body Position Spring mỗi lần `15–20`.
2. Tăng Maximum Body Acceleration mỗi lần `20–30` nếu body không bắt kịp.
3. Giữ Pelvis Linear Limit trong `0.10–0.16`.
4. Nếu có rung, tăng Body Position Damping mỗi lần `2–3`.

### Nhân vật quá cứng

1. Giảm Body Position Spring `10–15%`.
2. Giảm Angular Spring `10–15%`.
3. Tăng Default Joint Limit khoảng `3–5` độ.
4. Không giảm Pelvis Spring trước; hông cần ổn định để root gameplay và puppet không tách nhau.

### Nhân vật rung hoặc giật

1. Tăng Angular Damping và Body Position Damping `10–15%`.
2. Nếu vẫn rung, giảm Maximum Angular/Body Acceleration.
3. Sau cùng mới giảm Spring.

### Muốn phản ứng đòn đánh mềm hơn

1. Giảm Hit Strength về khoảng `0.30–0.40`.
2. Tăng Impulse Multiplier từng bước `0.02`.
3. Giữ Free strength mặc định để nhân vật tự đứng lại sau HitStun.

## Checklist sau mỗi lần chỉnh

- Idle ít nhất 3 giây: đầu cao hơn hông, hông không rung.
- Run và đổi hướng: puppet theo capsule, không bị kéo lê.
- Jump: silhouette còn đọc được, tay chân được phép trễ.
- Nhận hit: có phản ứng nhưng không xuyên sàn.
- Knockout rồi hồi phục: body mềm khi ngã và tự đứng lại khi phase trở về `Free`.
- Player và Bot: cả hai dùng chung asset nên phải kiểm tra cả hai nếu thay đổi lớn.

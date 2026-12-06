# Paw Arena — Physics-first Active Ragdoll Master Architecture

Phase 01B + 01C • R06-E • Unity 6000.4.2f1 • 2026-12-04

## Quyết định tổng thể

Chọn **physics-first có hỗ trợ motor hữu hạn**: Target dạng bộ đệm pose → Physics Rig độc lập 15 body / 14 joint → Visual Rig nguyên bản 22 bone + 72 corrective. Một `CharacterSimulation` duy nhất ghi lực, torque và joint drive. Pelvis là gốc vật lý; không có capsule kéo cả ragdoll đi theo.

Đây là thiết kế và bằng chứng kiểm chứng giới hạn, **không phải hệ gameplay mới đã triển khai**. Mesh, weight, rest skeleton, corrective delta, prefab production, scene và global physics settings được bảo vệ bằng checkpoint. Lượt này không dựng Physics Rig production, không thay V20 và không xóa code cũ.

Trạng thái mục tiêu: **PHYSICS-FIRST MASTER ARCHITECTURE READY FOR PHYSICS RIG IMPLEMENTATION**, chỉ khi `Package_Validation.json` và `Evidence/Protection_Verification.json` đạt. Nghĩa là có thể bắt đầu Phase02 trong candidate riêng, không có nghĩa production-ready.

## Bảy lớp và feedback

Intent → Action State → Procedural Motion → Active Physical Control → Physics → Deformation → Presentation. Feedback từ body/contact thực tế quay lại State, Balance và Motion ở fixed tick kế tiếp. Gameplay rules có thể yêu cầu hành động; không được tự sửa body. Presentation không quyết định damage hoặc grounded.

Đọc theo thứ tự: `Contract_Index.md` → `Physics_Ownership_Contract.md` → `Physics_Rig_Design.md` → `Joint_Space_Convention.md` → motion/actions/deformation/execution/data contracts → audit/migration → `Implementation_Roadmap.md`. Dữ liệu JSON và Mermaid là bản máy đọc được của cùng quyết định, không phải bộ tham số đã tune xong.

## Asset và bằng chứng

R06 nguồn đã khóa: 12.269 vertices, 24.384 triangles; Unity import 14.698 vertices do split thuộc tính, không phải đổi topology nguồn. Visual22bone,72shape,4material, max4influence; Generic; unit root scale. Chiều cao neutral 2,121281m, scale import0,4887082279. Dữ liệu đo trước đó được giữ nguyên trong Evidence kèm hash, không làm lại Mesh Audit.

Số đo khớp cho thấy đùi0,334757m và cẳng chân0,113475m (74,68/25,32). Đây là rủi ro collider/ankle thật; không suy collider hay khối lượng từ chiều dài bone. Các weighted bounds chỉ là seed fitting.

Spike Unity riêng: 15/15 case đạt, kiểm tra công thức local joint target, parent rotation, whole-character rotation, mirrored frame, quaternion sign, near180 và hinge. Lượt khởi tạo sai đã lưu lại; sửa thứ tự đồng bộ pose trước khi tạo joint, không nới ngưỡng. Spike không tải mesh R06, không test toàn thân/contact/gameplay.

## 30 câu trả lời nghiệm thu kiến trúc

1. **Kiến trúc mới?** Ba representation tách biệt và bảy lớp kể trên; chuyển động chính từ body động và finite drive, không từ clip trực tiếp đè lên visual.
2. **Physics authority?** PhysX tích phân; một coordinator ghi commands. Lifecycle có lease riêng khi simulation bị tắt. Gameplay/camera/network không là writer thứ hai.
3. **Motor assistance?** Lực ngang pelvis/COM và torque đứng thẳng/quay có ngân sách hữu hạn, relative-platform velocity, impact-yield; không velocity overwrite hay vertical hover servo. Chi tiết trong Motion_And_Muscle_Contracts.
4. **Bao nhiêu body?** 15 body động,14 structural joint; grip có thể thêm constraint tạm và được đếm riêng.
5. **Vì sao layout này?** Giữ Hand để nắm và Foot để support; gộp Spine+Chest để giảm constraint ở torso. So sánh11/15/16 và fallback13 đã ghi; không chọn theo số bone V20.
6. **Joint freedom?** Translation khóa; elbow/knee bản lềX; torso/head/shoulder/wrist/hip/ankle limited3axes. Joint table ghi envelope seed; Phase02/03 phải kiểm chứng.
7. **Joint space?** Child-attached, connected-parent, world=false, swap=false; frame trực chuẩn tay phải; pivot world chung đổi sang hai local anchor. `T=inv(J)*inv(Rd)*R0*J`, có inverse identity và spike.
8. **Muscles?** Profile immutable theo nhóm/action; kp/kd/torque cap/ramp/slew có đơn vị. Relaxed/Locomotion/Jump/Punch/Grab/Lift/Stunned/KO/Recovery blend hữu hạn; không copy gain V20.
9. **Balance feedback?** Actual contacts, support plane/hull, COM/velocity, tilt, platform velocity và slip từ completed tick. Cho phép ngã khi vượt ngân sách; COM nằm trong hull không phải chứng minh ổn định động.
10. **Run và Jump?** Một Run gait điều khiển target chân và posture; Jump một request/sequence với một impulse budget. Trong không trung arms vẫn độc lập; landing theo actual contact.
11. **Tay tự nhiên?** Gravity + inertia + soft rest attraction + damping + collision. So sánh passive/soft/medium/strong; không wrist kinematic hoặc sóng sin làm nguồn chính.
12. **Punch/Grab/Lift độc lập?** Mỗi tay có state riêng; tay đang giữ không punch trước release, tay kia vẫn punch. Lift hai tay dùng cùng object/load budget. Đây là policy đề xuất cần playtest.
13. **Nhiều action cùng lúc?** Global override và grip safety ưu tiên; resolver duy nhất phối target/activation và torso contribution, không cộng Euler hay cho nhiều script đè Chest.
14. **Physical grabbing?** Compliant ConfigurableJoint tại contact anchor thật; authority validation, finite break budgets, two-hand loop coordination, collision-ignore lease; không parent object vào tay hay kéo bằng MovePosition.
15. **Visual nhận physics?** Mỗi bone dùng `Wvisual=Wphysical*K`, đổi lại qua actual visual parent. Tính cả position/rotation, không áp offset/scale hai lần. Mapping22bone nằm trong JSON.
16. **Clavicle?** Giữ local rest trước, UpperArm vẫn bám world anchor thật. Compensation nhỏ chỉ sau gate Phase04; không thêm body clavicle hoặc sửa rest ngầm.
17. **72 correctives?** Source driver expressions+FCurve+measured basis, từ pose đang hiển thị thực tế sau mapping; exact-name cached lookup; source activation×100. Không Unity Euler, không suy tên shape. Runtime evaluator chưa triển khai.
18. **Execution order?** Intent queue → feedback n-1 → state/planners/resolver → sole writer → Unity physics n → contact collector; render interpolation một lần → mapping → correctives → sockets/camera.
19. **Network?** Offline local authority hiện tại; tương lai server/host sở hữu cả interaction island. Remote snapshot presentation, không joint nối hai authority khác nhau; transport deferred, không cài framework lúc này.
20. **V20 xác nhận gì?** Capsule velocity motor, puppet bám capsule, arms kinematic ngoàiKO, wrist anchor kinematic, blanket puppet self-collision ignores, root-body hold, nhiều visual writers có thứ tự, old mesh compatibility. Đây là giới hạn với target mới, không mặc định tất cả là bug trong thiết kế cũ.
21. **Giữ gì?** Match/inventory/health/attribution domain, item IDs, bot decisions, camera modes, UI input gates, explicit bone registry và những cơ chế cleanup/caching hữu ích.
22. **Refactor gì?** Combat phase độc quyền → parallel actions; hit cone → contact rule; visual arm math → target generator; health/hold/lifecycle tách authority; maps nhận actor snapshots/requests.
23. **Xây lại gì?** Authoritative physics tree, drives/muscles, bounded motor/balance, gait/jump, physical grip và source-equivalent runtime correctives.
24. **Retire gì?** Animator clip writer, pose-restorer và puppet V20 khỏi **candidate R06 physical play** sau gate. Không xóa chúng; legacy/preview vẫn còn để rollback.
25. **Migration thứ tự?** Phase02 passive →03drives →04mapping/correctives →05balance →06arms →07Run →08Jump →09actions →10grips →11combos →12polish →13gameplay →14cosmetics →15network →16cutover. Network contracts/spikes có thể làm sớm, không chặn passiveoffline.
26. **Chưa runtime verified?** Full15-body stability, collider fit, gain tuning, short ankle, mapping trên actual dynamics, runtime72drivers, combined gameplay,8actorperformance và network. Spike chỉ two-body.
27. **Blocker/risk?** Không còn blocker thiết kế để dựng candidate passive. Collider/ankle, shoulder/clavicle, corrective evaluator, shared grips, root assumptions, cosmetics và network là gate/risk trước các phase tương ứng; không được bỏ qua để cutover.
28. **Phase02 làm chính xác gì?** Candidate riêng,15bodies14joints passive, primitivecolliders, explicitframes/anchors, localpairpolicy, full-rig lifecycle reset, drop/impact fixtures và diagnostics. Không Run/Punch/Grip implementation, không đổi prefab Main.
29. **Phase02 dùng contract nào?** Ownership, RigDesign, JointSpace, BoneOwnership, CollisionPolicy, Configuration, Lifecycle, Anatomy và AcceptanceCriteria; dữ liệu source import đã khóa.
30. **Nghiệm thu Phase02?** Đúng15/14 tree và unit scale; anchor đồng vị trí lúc bind; không NaN/explosion; passivefall/impulse và overlap trong ngưỡng đã đóng băng; đủ reset/cleanup; không mesh/rest/weight change; human review collider fit. Chi tiết trong Phase02_Construction_Brief và metricsJSON.

## Open decisions có chủ sở hữu/gate

Physics engineer: collider fit, masses/gains/friction/limits và fallback13 quyết định ở Phase02/03. Technical artist: clavicle mapping và acceptable deformation envelope ở Phase04. Gameplay owner: độc lập tay, stun-hold, jump-with-load ở Phase09/11. Performance owner: target hardware/build budget trước Phase12 benchmark. Network engineer: transport/latency/snapshot budget trước Phase15. Không quyết định nào cho phép âm thầm redesign R06.

## Giới hạn của báo cáo

Source evidence có path/line/hash và asset references; textual dependency graph không phải semantic compiler graph. Không chạy lại toàn bộ game regression. Existing source visual caveats (vai/cổ/ankle/tail) còn nguyên. Docs/spike hoàn thành không đồng nghĩa gameplay đẹp hoặc ship-ready. Kiểm tra `Architecture_Validation_Status.json` trước khi đọc bất kỳ nhãn PASS nào.

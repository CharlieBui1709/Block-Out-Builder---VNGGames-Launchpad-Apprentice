# Block Out! Builder

Bản dựng lại cơ chế trượt khối về cửa cùng màu, lấy cảm hứng từ Block Out! của Grand Games. Làm cho bài Launchpad Apprentice, vị trí Builder.
Người làm: Bùi Hữu Đức Huy.
Bài nộp: LA-316470_Builder_BuiHuuDucHuy

- **Chơi thử:** https://charlie-bui.itch.io/block-out-alternative-build
- **Mã nguồn:** https://github.com/CharlieBui1709/Block-Out-Builder---VNGGames-Launchpad-Apprentice
- **Engine:** Unity 6 (6000.3), C#, WebGL
- **Nhật ký dùng AI:** [AI_LOG.md](AI_LOG.md)

## Cách chơi
Kéo khối bằng chuột. Mỗi lần kéo rồi thả là một nước đi. Khối chỉ trượt thẳng, dừng ở ô trống cuối cùng trước vật cản. Đưa khối ra cửa cùng màu, cửa phải rộng bằng khối, để khối thoát. Thoát hết khối trước khi hết giờ thì thắng, được 1 đến 3 sao theo số nước so với số nước mục tiêu (Target hiển thị trên màn hình). Nút Restart chơi lại màn, nút Pause có Resume, Restart và Menu.

## Cấu trúc
Hai scene: `MainMenu` (menu chọn màn) và `Gameplay` (chơi). Menu nạp Gameplay qua `SceneManager`. Âm thanh nằm trong prefab `Assets/Prefabs/Audio.prefab`, dùng chung hai scene.

## Thêm màn
Dữ liệu màn nằm trong `Assets/Levels/Resources/levels.json`, mảng `levels`. Thêm màn 6 là thêm một phần tử vào mảng, không sửa code (menu tự thêm ô màn mới). Khối mặc định 1×1. Khối chữ nhật thêm `w`, `h`. Hình khác (chữ L) thêm `cells` là các ô so với góc trên trái. Cửa nhiều ô dùng `from` và `to`. Khối chỉ thoát qua cửa cùng màu phủ hết bề ngang (cửa trên, dưới) hoặc bề cao (cửa trái, phải) của khung bao quanh khối, nên khối rộng cần cửa rộng.

## Công cụ kiểm màn (solver)
Menu `Tools > Block Out > Verify Levels` chạy A* trên chính luật của game, báo mỗi màn có giải được không và số nước tối thiểu. Số nước mục tiêu (trường `par` trong `levels.json`) đều do solver xác nhận và được khóa trong test (`SolverTests`). Có 42 test EditMode cho luật, khối nhiều ô, cửa và solver.

## Nguồn và tài nguyên
- Mã, bố cục màn và hình UI (nút, banner, khối, cửa, sao...): tự làm, UI vẽ trong Figma. Không dùng code hay tài nguyên của game gốc.
- Font: font mặc định của Unity (`LegacyRuntime.ttf`).
- Animation: code riêng (`UiTween`), không dùng thư viện tween.
- **Âm thanh và nhạc: [Kenney](https://kenney.nl) (Kenney Game Assets), giấy phép [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).** Kenney ghi trên trang hỗ trợ rằng ghi nguồn không bắt buộc, nhưng nên nhắc tên "Kenney". Các pack dùng:
  - [UI Audio](https://kenney.nl/assets/ui-audio): tiếng nút bấm (`switch29`, đã cắt 100 ms im lặng ở đầu và tăng âm).
  - [Interface Sounds](https://kenney.nl/assets/interface-sounds): chọn khối, pause, resume, đếm ngược, cảnh báo giờ, sao.
  - [Impact Sounds](https://kenney.nl/assets/impact-sounds): tiếng khối rơi và bị chặn.
  - [Music Jingles](https://kenney.nl/assets/music-jingles): tiếng thắng (`jingles-hit_00`) và thua (`jingles-pizzicato_03`).
  - Music Loops: nhạc nền "Italian Mom". Giấy phép CC0 ghi trong file `License.txt` của pack (Music Loops 1.1, Kenney). Trang `kenney.nl/assets/music-loops` không mở được lúc mình kiểm tra nên không dẫn link riêng; pack nằm trong bộ [Kenney Game Assets All-in-1](https://kenney.nl/assets).
  - Danh sách từng file: `Assets/Audio/CREDITS.txt`.

## Trả lời 4 câu

**1. Bạn chọn game nào, và vì sao?**
Block Out!. Cơ chế gọn: một thao tác (kéo khối), một luật thoát (đúng màu, đủ rộng), nên 72 giờ đủ để làm cho mượt. Phần chiều sâu nằm ở thứ tự nước đi, rất hợp để viết solver (điểm cộng của đề) và để tăng độ khó chỉ bằng cách đổi dữ liệu màn. Nó cũng hợp thế mạnh UI/UX của mình: cảm giác kéo thả là phần quan trọng nhất.

**2. Bạn làm được gì, chưa làm được gì?**
Làm được:
- Cơ chế đủ: kéo theo một trục, khối dừng trước vật cản, cửa đúng màu và đúng bề rộng, thắng, thua do hết giờ, đếm ngược 3-2-1, Restart, Pause, Resume.
- 5 màn trong JSON, có khối nhiều cỡ và chữ L, cửa rộng, tường. Thêm màn không cần sửa code.
- Solver A* và công cụ kiểm màn, 42 test. Số nước mục tiêu của từng màn do solver xác nhận.
- Main Menu, chọn màn có khóa, sao tính theo từng lần chơi (mở lại game thì bắt đầu từ đầu), màn hình thắng với đánh giá sao, thông báo "Blocked" và "Too wide" khi khối bị chặn.
- UI tự vẽ, âm thanh, nhạc nền, công tắc Sound và Music, mixer tách SFX và nhạc.

Chưa làm hoặc còn yếu:
- Chưa có người chơi thật thử, chỉ mình mình chơi. Độ khó và thời gian mỗi màn dựa trên solver và suy luận, chưa có số liệu người chơi.
- Chưa có Undo, gợi ý, thanh chỉnh âm lượng, tùy chọn bật ký hiệu màu cho người mù màu (ký hiệu có trên khối, không có trên cửa).
- Chưa kiểm kỹ trên điện thoại thật và các tỉ lệ màn hình lạ. Dùng canvas co giãn theo màn hình nên dự kiến ổn, nhưng chưa thử.
- Vòng chơi đầy đủ trong Play mode (menu, chơi, thắng, về menu) mình chưa chạy trọn một lượt sau lần thêm Main Menu cuối cùng.
- Code còn chỗ chưa gọn: `UiManager` dài (hơn 1.100 dòng), nên tách tiếp.

**3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?**
Màn 1: lưới 5×5, 3 khối 1×1, 3 màu, mỗi khối chỉ cần một nước (đỏ phải đi trước xanh dương), mục tiêu 3 nước, thời gian 120 giây (40 giây mỗi nước). Màn 5: lưới 6×7, 10 khối, 5 màu, 5 cỡ khối (1×1, 2×1, 2×2, 2×3, 3×2), 6 cửa nhiều cỡ, target 18, 120 giây (khoảng 6,7 giây mỗi nước).

Mỗi màn tăng một trục khó, không tăng đồng loạt:
- Màn 1: học luật kéo và thoát. Không có gì chặn.
- Màn 2: thêm tường và cửa sai màu. Cửa khác màu là vật cản, khối dừng ngay trước nó. Kéo mà khối không nhúc nhích được thì không tính nước, nên học không bị phạt.
- Màn 3: khối nhiều ô và chữ L. Cửa hẹp thì khối rộng không qua được, và thứ tự nước đi bắt đầu quan trọng.
- Màn 4: chuỗi chặn dài hơn, khối lớn bị khối nhỏ chặn nên phải gỡ từ ngoài vào trong. Đồng hồ ngắn hơn.
- Màn 5: kiểm tra tổng hợp. Nước đầu tiên thường không phải để ra cửa mà để dọn chỗ, nên phải lập kế hoạch cả bàn. Một nước sai có thể khóa hàng và buộc chơi lại.

Số nước mục tiêu đi 3, 5, 7, 13, 18 (solver xác nhận), thời gian mỗi nước giảm 40, 24, 15,7, 7,7, 6,7 giây. Mình dùng solver để kiểm bố cục: khi nó cho số nước mục tiêu thấp hơn dự tính (màn 4 bản đầu có đường tắt, 11 thay vì 12), mình thiết kế lại màn đó với khối nhiều cỡ thay vì chấp nhận.

**4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?**
Mời 5 đến 8 người chơi thử và ghi lại họ kẹt ở đâu, thua mấy lần, bỏ cuộc ở màn nào. Mình tin dữ liệu này hơn mọi suy luận của solver, vì solver chỉ cho biết màn giải được, không cho biết người chơi thấy khó hay chán. Sau đó:
1. Sửa độ khó và thời gian theo số liệu đó.
2. Thêm Undo một nước và gợi ý nhẹ ở màn 1 (làm sáng khối đi được sau vài giây đứng yên).
3. Dùng solver sinh và lọc màn, để lên 20 đến 30 màn mà không phải thiết kế tay từng màn.

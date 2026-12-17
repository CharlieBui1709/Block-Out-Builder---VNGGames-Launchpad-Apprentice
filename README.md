# Block Out! Builder

Bản dựng lại cơ chế trượt khối về cửa cùng màu, lấy cảm hứng từ Block Out! của Grand Games. Làm trong 72 giờ cho bài Launchpad Apprentice Builder.

**Chơi thử:** [link WebGL]
**Engine:** Unity 6 (C#), WebGL

## Cách chơi
Kéo khối bằng chuột. Khối dừng ở ô trống cuối cùng trước vật cản. Đưa khối đến cửa cùng màu để xóa nó. Xóa hết khối trước khi hết giờ để thắng.

## Điều khiển
- Chuột: kéo khối. Một lần kéo và thả là một nước đi.
- Chơi lại: nút ở HUD.

## Thêm màn
Màn nằm trong `Assets/Levels/Resources/levels.json`, trong mảng `levels`. Thêm màn 6 bằng cách thêm một phần tử vào mảng, không cần sửa code. Khối mặc định là 1×1. Khối chữ nhật thêm `w` và `h`, hình khác (như chữ L) thêm danh sách `cells` là các ô tương đối so với góc trên trái. Cửa rộng nhiều ô bằng `from` và `to`. Một khối chỉ thoát qua cửa cùng màu phủ hết bề ngang (cửa trên, dưới) hoặc bề cao (cửa trái, phải) của khung bao quanh khối, nên khối rộng cần cửa rộng.

## Solver
Menu `Tools > Block Out > Verify Levels` kiểm tra từng màn có giải được không và số nước tối thiểu.

## Dùng AI
Xem [AI_LOG.md](AI_LOG.md).

## Nguồn và tài nguyên
- Font: [tên, giấy phép]
- Âm thanh: [tên, nguồn, giấy phép]
- Tween: [nếu dùng LeanTween/DOTween]

## Trả lời 4 câu
1. Bạn chọn game nào, và vì sao?
2. Bạn làm được gì, chưa làm được gì?
3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?
4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

# Nhật ký dùng AI

Công cụ: **Claude Code** (kèm Unity MCP để điều khiển Unity Editor). AI dùng để **viết script**. Ý tưởng, thiết kế, điều hướng, chơi thử và vẽ UI là việc của mình.

| Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
|---|---|---|---|
| Script cơ chế chơi (bàn chơi, kéo thả, thắng, thua, sao) | Claude Code | Viết code theo luật mình đặt ra: khối trượt thẳng, dừng trước vật cản, ra cửa cùng màu | Mình chốt luật (cửa khác màu là vật cản, cửa phải phủ hết bề ngang khối). Mình chơi thử, thấy chữ L lọt cửa hẹp trông sai, nên yêu cầu đổi luật |
| Công cụ kiểm màn (solver) | Claude Code | Viết solver tìm số nước tối thiểu | Bản đầu quá chậm (màn 3 chạy hơn 11 phút), yêu cầu làm lại cho nhanh. Mình dùng kết quả để kiểm 5 màn |
| Dữ liệu và thiết kế 5 màn | Claude Code | Đưa bố cục nháp, đổi dữ liệu sang JSON | Mình định hướng độ khó từng màn, yêu cầu nâng màn 4, 5 lên khối nhiều cỡ, kiểm lại bằng solver |
| Script UI (HUD, thẻ thắng thua, Pause, Main Menu) | Claude Code | Viết code dựng giao diện, gắn sprite, chọn màn, tính sao | **UI tự vẽ trong Figma.** Mình đưa mẫu tham khảo, chỉ ra từng chỗ chưa ổn (mũi tên cửa, độ dày khung, góc nút, đường viền ở khối L) để AI sửa |
| Script âm thanh (SFX, nhạc nền, mixer) | Claude Code | Viết trình quản lý âm thanh, nối clip vào slot | Mình chọn nhạc nền, tiếng nút, tiếng thắng từ Kenney. Mình tạo Audio Mixer. Mình chọn tiếng còn lại theo số đo |
| Playtest và sửa lỗi | Mình chơi, Claude Code sửa code | Sửa lỗi theo mô tả và ảnh chụp mình gửi | Mình tự chơi, tìm lỗi, quyết định sửa gì |

**Mình kiểm AI bằng:** chạy test (42 test EditMode), dùng solver kiểm màn, và chơi thử.
**Link UI Kit trên Figma**: https://www.figma.com/design/2oYl3uDA7tKswdh38N7uyX/UI-Kit---VNG?node-id=0-1&t=T2U4TsXLHIfmVyAv-1

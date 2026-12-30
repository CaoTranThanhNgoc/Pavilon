# PanPastryNe: Phác thảo thiết kế / Design Sketch

> **v0.2 (bản phác thảo gọn)**, 31/10/2026. Unity 6 · URP 2D · **Mobile, màn ngang** 1920×1080 · song ngữ **VI / EN** · **không quảng cáo**.
> Mục tiêu bản này: chốt hướng đi và các con số khởi điểm. Phần chi tiết sẽ làm chỉn chu ở bản sau.

---

## 1. Ý tưởng một câu

**VI:** Vận hành một tiệm bánh kiêm quán ăn nhanh. **Dây chuyền** làm bánh tự động, **bếp** nấu món theo đơn, **sảnh** phục vụ và bán. Ba khâu phải chạy đều nhau thì tiền mới chảy vào.
**EN:** Run a bakery-diner: an automated **pastry line**, a **kitchen** that cooks to order, and a **dining hall** that serves and sells. Keep all three in balance to keep the money flowing.

**Nguyên tắc mô phỏng:** không có nguyên liệu chi tiết. Chỉ có **một tài nguyên chung là “Nguyên liệu / Supplies” 📦**, do xe tải chở tới. Mọi thứ được tính **theo món**.

---

## 2. Ba khâu và vai trò của 2 folder food

```
  🚚 Xe tải ──📦──▶ [1] DÂY CHUYỀN ──🥐──▶ Tủ bánh ─┐
  (Supplies)         PASTRY LINE                    ├──▶ [3] SẢNH / HALL ──▶ 💰 ⭐
               └─📦─▶ [2] BẾP ─────────🍔──▶ Quầy ra món ┘
                        KITCHEN
```

| Khâu | VI / EN | Món dùng | Cách chạy |
|------|---------|----------|-----------|
| 1 | Dây chuyền bánh / Pastry Line | `Food_Pastry` (bánh, kẹo) | **Tự động:** 📦 chạy trên băng chuyền, vào máy, ra bánh. Bánh đổ vào **tủ bánh**. |
| 2 | Bếp / Kitchen | `Food_fast` (món nóng) | **Theo đơn:** đầu bếp chỉ nấu khi có đơn, mỗi món tốn 📦. |
| 3 | Sảnh / Hall | cả hai + đồ uống | Khách ngồi bàn gọi **món chính + (bánh) + (đồ uống)**. Có **quầy mang đi** bán bánh trực tiếp. |

**Điểm nối 3 khâu:** một đơn chỉ hoàn tất khi đủ món. Nếu dây chuyền thiếu bánh hoặc bếp chậm, khách ở sảnh phải chờ và nổi giận. Nút thắt luôn rõ ràng và luôn dời chỗ.

---

## 3. Tận dụng asset cho băng chuyền và máy

Asset hiện chưa có băng chuyền hay máy. Ta **ghép từ các hình có cấu trúc tương tự** để phác thảo trước, vẽ riêng sau (nếu cần).

| Thành phần game | Ghép từ asset | Ghi chú |
|-----------------|---------------|---------|
| Băng chuyền ngang | `Other Assets/BrownBox2` (479×185, dải dài) | Lặp tile, cuộn UV để tạo cảm giác chạy. Thêm vạch ngang bằng code/shader. |
| Băng chuyền dọc | `ShoesCarpet1/2` (190×543) | Dùng cho đoạn rẽ lên bếp. |
| Thân máy làm bánh | `FTable1–5` (quầy chữ L) | **5 màu = 5 cấp máy**: FTable1 (cấp 1) → FTable5 (cấp cao). |
| Đầu máy / lò | `KitchenSet` | Đặt chồng lên FTable, hơi nước bằng particle. |
| Bảng tên món trên máy | `Display1/2` (bảng dọc) + icon món | Biết ngay máy đang làm món gì. |
| Khay ra bánh | `Display3–6` (khay tròn/vuông 4 màu) | Màu khay trùng màu cấp máy. |
| Thùng 📦 trên băng chuyền | `CloseBox` → `OpenBox` | Thùng đóng chạy vào máy, thùng mở là đã dùng. |
| Tủ bánh (kho đệm) | `DonutsDisplay`, `CakeTable` | Thanh đầy hoặc cạn đặt ngay trên tủ. |
| Máy đồ uống | `DrinkBox1–3` | Nước suối, nước ép, nước lon. |
| Hàng lỗi / bỏ | `TrashCan` | Khi tủ đầy, bánh rơi vào thùng rác (lãng phí, cảnh báo). |
| Xe nhập hàng | `Car01–03` | 3 xe = 3 cấp xe tải. |
| Quầy mang đi | `CashRegister` + `TableDish` | Khách mua bánh, không cần ngồi. |
| Quầy ra món của bếp | `Dishes`, `plates` | Bồi bàn lấy món tại đây. |

---

## 4. Con người: tái dùng sprite theo cấp

Không vẽ thêm nhân vật. Mỗi vai **dùng chung sprite** và phân cấp bằng **màu (tint) + huy hiệu + tốc độ anim**.

| Vai / Role | Sprite gốc | Cấp 1 → 2 → 3 (phân biệt bằng) |
|------------|-----------|--------------------------------|
| Đầu bếp / Chef | `Chef` (Cooking, WaitForOrder1/2) | Huy hiệu ★ / ★★ / ★★★ trên đầu, anim nhanh 1.0× / 1.25× / 1.5× |
| Bồi bàn / Waiter | `Waiters` (11 anim) | Tint tạp dề: trắng / xanh / vàng, cấp 3 bưng 2 đĩa (`Walk_FrontW2Plates`) |
| Công nhân dây chuyền / Line Worker | **tái dùng `Waiters`** (Walk_SideWPlate = bưng thùng) | Tint áo cam, đứng ở máy để “sửa kẹt” |
| Quản lý / Manager | **tái dùng `Chef`** + tint xám | Một quản lý mỗi khu, giúp khu đó tự chạy |
| Khách thường | `Customer01–08` | |
| Khách VIP | `Customer09–10` | Trả ×2 tiền, kiên nhẫn ×0.6 |

Trạng thái khách đã có anim sẵn, nên ta map thẳng: `StandAndWait` → `ReadMenu` → `CallWaiters` → `Waiting For the Food` → `Bored` → `Angry` / `Eat`, `Drink` → `Satisfied`.

---

## 5. Thực đơn khởi điểm (bản phác thảo)

Mỗi món có **nhãn ẩm thực**: 🇻🇳 **Món Việt** hoặc 🍔 **Món Âu / Western**. Giá và thời gian là **con số gốc ở cấp 1**. 📦 = số Supplies tốn cho mỗi món.

**Quy tắc tên món song ngữ:** tên riêng của món Việt **giữ nguyên ở cả hai ngôn ngữ** (Phở, Bánh mì, Cơm tấm…). Chỉ dịch những món có tên tiếng Anh phổ biến.

**Ảnh món:** **chỉ dùng hình có sẵn** trong `Food_fast`, `Food_Pastry` và `Other Assets`. Món Việt lấy hình gần giống nhất trong đó (ví dụ `Soup` làm Phở, `Food_fast/2` làm Bánh mì), không vẽ thêm.

### 5.1 Dây chuyền bánh / Pastry Line

| Món (VI = EN nếu giữ nguyên) | Nhãn | Ảnh | Thời gian | Giá | 📦 | Mở khoá |
|------------------------------|------|---------|-----------|-----|----|---------|
| Bánh quy / Cookie | 🍔 | `Food_Pastry/1` | 3s | 4 | 1 | Có sẵn |
| Bánh da lợn | 🇻🇳 | `Food_Pastry/17` | 4s | 6 | 1 | 300 |
| Bánh sừng bò / Croissant | 🍔 | `Food_Pastry/2` | 5s | 9 | 2 | 1K |
| Bánh cuốn lá dứa / Pandan Roll | 🇻🇳 | `Food_Pastry/4` | 6s | 13 | 2 | 4K |
| Donut | 🍔 | `Food_Pastry/5` | 6s | 15 | 2 | 10K |
| Bánh flan / Flan | 🇻🇳 | `Food_Pastry/16` | 8s | 24 | 3 | 30K |
| Cupcake | 🍔 | `Food_Pastry/19` | 9s | 30 | 3 | 80K |
| Bánh kem lát / Cake Slice | 🍔 | `Food_Pastry/40` | 14s | 75 | 5 | 300K |

### 5.2 Bếp / Kitchen

| Món | Nhãn | Ảnh | Thời gian nấu | Giá | 📦 | Mở khoá |
|-----|------|---------|---------------|-----|----|---------|
| Trứng ốp la / Fried Egg | 🍔 | `Food_fast/3` | 4s | 8 | 1 | Có sẵn |
| Bánh mì | 🇻🇳 | `Food_fast/2` | 5s | 12 | 1 | 500 |
| Khoai tây chiên / Fries | 🍔 | `Food_fast/6` | 5s | 12 | 1 | 2K |
| Gỏi cuốn | 🇻🇳 | `Food_fast/22` | 7s | 20 | 2 | 6K |
| Burger | 🍔 | `Food_fast/13` | 9s | 32 | 3 | 15K |
| Phở | 🇻🇳 | `Other Assets/Soup` | 10s | 40 | 3 | 40K |
| Gà rán / Fried Chicken | 🍔 | `Food_fast/1` | 12s | 50 | 4 | 100K |
| Cơm tấm | 🇻🇳 | `Food_fast/27` | 12s | 55 | 4 | 200K |
| Pizza | 🍔 | `Food_fast/39` | 18s | 110 | 6 | 500K |
| Lẩu / Hotpot | 🇻🇳 | `Food_fast/40` | 22s | 150 | 8 | 1.2M |

### 5.3 Đồ uống / Drinks

| Món | Nhãn | Asset | Thời gian | Giá | 📦 | Mở khoá |
|-----|------|-------|-----------|-----|----|---------|
| Trà đá / Iced Tea | 🇻🇳 | `Other Assets/Cup` | 2s | 2 | 0 | Có sẵn |
| Nước suối / Water | 🍔 | `Bottle3` | 2s | 3 | 0 | Có sẵn |
| Nước mía / Sugarcane Juice | 🇻🇳 | `Bottle6` | 3s | 6 | 1 | 1.5K |
| Cà phê sữa đá | 🇻🇳 | `Food_fast/26` | 4s | 9 | 1 | 5K |
| Nước ngọt / Soda | 🍔 | `Food_fast/7` | 2s | 8 | 1 | 8K |

### 5.4 Khẩu vị khách: lý do để có hai nhóm món

Mỗi khách có **khẩu vị**, hiện bằng icon nhỏ 🇻🇳 hoặc 🍔 trên bong bóng gọi món:

| Khách | Khẩu vị | Tỉ lệ đầu game |
|-------|---------|----------------|
| `Customer01–04` | Thích món Việt 🇻🇳 | 50% |
| `Customer05–08` | Thích món Âu 🍔 | 50% |
| `Customer09–10` (VIP, từ 4⭐) | Gọi **cả hai** loại trong một đơn | |

- Khách gọi **chủ yếu (khoảng 80%) món đúng khẩu vị**. Nếu thực đơn chưa có món đúng khẩu vị, họ vẫn gọi món khác nhưng **không cho tiền boa**.
- **Quyết định vận hành:** mở món theo hướng nào trước, và cân đối máy/bếp giữa hai nhóm. Mở lệch một phía thì một nửa số khách sẽ ít lãi.
- Về sau có thể làm **sự kiện theo mùa**, ví dụ Tết (món Việt ×2 giá) hay Giáng sinh (món Âu ×2), dùng khoảng 60 món dự trữ trong 2 folder food.

---

## 6. Cân bằng chỉ số: “vừa sức, không quá dễ”

### 6.1 Công thức nâng cấp

| Thứ được nâng cấp | Chi phí cấp L | Hiệu quả mỗi cấp | Mốc thưởng |
|-------------------|---------------|-------------------|-----------|
| Máy / quầy món | `gốc × 1.15^L` | Tốc độ +5% | Cấp 10/25/50: **giá món ×1.5** |
| Xe tải 📦 | `200 × 1.18^L` | Sức chở +2 thùng | Cấp 10/25: đổi xe (`Car02`, `Car03`) |
| Thuê nhân viên | `gốc × 1.6^n` (n = số người đã có) | +1 người | |
| Nâng cấp nhân viên ★ | ★2: 10× giá thuê · ★3: 50× | Theo bảng mục 4 | |
| Thêm bàn | `150 × 1.35^n` | +2 chỗ ngồi | |

- **Vì sao không quá dễ:** chi phí tăng theo cấp số nhân (1.15ⁿ), còn hiệu quả chỉ tăng tuyến tính (+5%). Nâng mãi một chỗ sẽ nhanh chóng **không còn đáng tiền**. Người chơi buộc phải tìm nút thắt và rải nâng cấp đều 3 khâu.
- **Năng suất thật = khâu chậm nhất** (Supplies, Line, Kitchen, Waiter, Seats). Thu nhập offline cũng tính theo khâu này, và chỉ tính tối đa **2 giờ** (nâng lên được).

### 6.2 Supplies 📦

- Xe tải ban đầu chở **20📦 mỗi 15s** (≈ 1.3📦/s), tốn **1 tiền / 📦**.
- Trứng ốp la lãi 7/món, bánh quy lãi 3/món. Ở đầu game, 📦 đủ dùng cho khoảng 1 máy + 1 bếp, rồi **xe tải trở thành nút thắt đầu tiên** sau khoảng 3 phút. Đây là bài học vận hành số 1.

### 6.3 Khách / Customers

| Chỉ số | Giá trị gốc | Thay đổi |
|--------|-------------|----------|
| Khách đến | 1 khách / 10s | Nhanh hơn theo ⭐ (5⭐ = 1 khách / 4s) |
| Kiên nhẫn xếp hàng | 40s | Giảm 10% mỗi cấp ⭐ (tiệm càng nổi càng khó tính) |
| Kiên nhẫn chờ món | 35s | Giờ cao điểm: ×0.75 |
| Số món mỗi đơn | 1–2 | Lên 3 món từ 3⭐ |
| Tiền boa | +20% nếu phục vụ trong 50% thời gian kiên nhẫn | |
| Khách bỏ về | −0.05⭐, mất cả đơn | |

**⭐ Đánh giá (1.0–5.0)** là chỉ số “độ khó tự điều chỉnh”: làm tốt thì ⭐ lên, khách đông và khó tính hơn, áp lực tăng theo năng lực của người chơi.

### 6.4 Nhịp tiến trình mục tiêu (để test cân bằng)

| Thời điểm chơi | Người chơi nên đạt |
|----------------|--------------------|
| 30 giây | Lần nâng cấp đầu tiên |
| 3 phút | Gặp nút thắt đầu (xe tải), mở món thứ 2 |
| 10 phút | Thuê bồi bàn đầu, có cả 3 khâu chạy |
| 30 phút | 3⭐, khoảng 6 món, quản lý khu đầu tiên |
| 2–3 giờ | Mở gần đủ thực đơn khởi điểm, chuẩn bị chi nhánh 2 |

### 6.5 Chơi liên tục và nhịp cao điểm / Endless Play & Rush

- Game **chạy liên tục, không có ca, không có màn hình kết thúc**. Mở game là chơi tiếp đúng chỗ cũ, bao lâu cũng được.
- **Nhịp cao điểm:** khoảng **mỗi 3 phút** có một đợt **Cao điểm / Rush** kéo dài **45 giây**. HUD hiện đếm ngược nhỏ “Cao điểm sau 0:40 / Rush in 0:40” để người chơi kịp chuẩn bị.

  | Giai đoạn | Thời lượng | Diễn biến |
  |-----------|------------|-----------|
  | Bình thường / Normal | khoảng 2:15 | Nhịp thường, lúc nạp 📦, làm sẵn bánh và nâng cấp |
  | Cao điểm / Rush | 0:45 | Khách ×2, kiên nhẫn ×0.75, VIP xuất hiện nhiều hơn. **Không ai bỏ về** thì cả đợt được thưởng ×1.5 |

- **Nút thắt báo theo thời gian thực** (toast + minimap + chấm đỏ trên tab khu), không đợi tới cuối ngày.
- Sau mỗi đợt cao điểm hiện một **thẻ tóm tắt nhỏ** ở góc màn hình (doanh thu đợt, số khách bỏ về, nút thắt). Thẻ tự ẩn sau 5 giây, không chặn thao tác.
- **Offline:** không có cao điểm. Thu nhập tính theo năng suất nhịp thường, tối đa 2 giờ.

### 6.6 Mốc doanh thu / Revenue Milestones

**Tổng doanh thu tích luỹ** là thước đo tiến trình chính, thay cho “mục tiêu ngày”. Mỗi mốc mở phần thưởng:

| Mốc | Phần thưởng (gợi ý) |
|-----|---------------------|
| 1K | Mở tab Nâng cấp, thưởng 200 💰 |
| 10K | Thuê được bồi bàn đầu tiên |
| 100K | Huy hiệu “Quán quen / Local Favorite”, thêm 2 bàn |
| 1M | Mở Quản lý khu đầu tiên |
| 10M | Mở Lẩu và VIP |
| 100M | Mở chi nhánh 2 |
| 1B+ | Mỗi ×10 tiếp theo: huy hiệu + danh hiệu mới |

- HUD có một **thanh tiến trình mốc** mảnh dưới ô tiền: “Còn 3.2K tới mốc 10K / 3.2K to 10K”.
- Đạt mốc có hiệu ứng ăn mừng ngắn (pháo giấy + âm thanh) kéo dài 1.5 giây, rồi tự tắt.

### 6.7 Bảng xếp hạng / Leaderboard (làm sau)

Ngay từ bản prototype đã **lưu sẵn các chỉ số trong save**, để sau này chỉ cần nối lên bảng xếp hạng:

| Bảng xếp hạng | Chỉ số | Vì sao công bằng |
|---------------|--------|------------------|
| Tổng doanh thu / Total Revenue | Doanh thu tích luỹ **khi online** | Không tính tiền offline, để người treo máy không vượt người chơi thật |
| Doanh thu mỗi phút / Revenue per Minute | Cao nhất trong 60 giây liên tục | Đo **tay nghề vận hành**, không phụ thuộc thời gian đã chơi |
| Cao điểm hoàn hảo / Perfect Rush Streak | Số đợt cao điểm liên tiếp không ai bỏ về | Thưởng người điều phối giỏi |

- **Nền tảng:** Google Play Games Services (Android) và Game Center (iOS). Không cần tự dựng server.
- **Chống gian lận cơ bản:** kiểm tra doanh thu/phút không vượt mức tối đa lý thuyết theo cấp máy hiện có, và tiền offline tách riêng một biến khác.

---

## 7. UX / UI trên mobile: những điều chốt sớm

### 7.1 Thao tác

| Cử chỉ | Tác dụng |
|--------|----------|
| Chạm | Chọn máy, quầy, bàn, nhân viên → mở bảng của vật đó |
| Kéo ngang 1 ngón | Di chuyển camera dọc theo dải 3 khu (có quán tính) |
| Chụm 2 ngón | Phóng to hoặc thu nhỏ (giới hạn 0.8×–1.3×) |
| Giữ nút nâng cấp | Nâng liên tục |
| Chạm vào toast cảnh báo | Camera trượt tới chỗ đang tắc |

### 7.2 Bố cục

1. **Thông tin nằm trên vật thể:** thanh tiến trình trên máy, số đơn chờ trên quầy, bảng món cạnh bàn (như ảnh tham khảo).
2. **3 trạng thái 🟢 🟡 🔴, luôn kèm icon** (chạy / chờ / tắc).
3. **Bảng nâng cấp dạng bottom sheet** (che ≤ 40%), luôn hiện **trước → sau** (`5.0s → 4.8s`).
4. **HUD:** trên cùng là 💰, 📦, ⭐; dưới trái là tab **Dây chuyền / Bếp / Sảnh**; dưới phải là **Nâng cấp**. Nút chính nằm trong vùng ngón cái chạm tới.
5. **Vùng chạm ≥ 96px** ở 1080p. Mọi chuyển động UI dùng ease-out 0.15–0.4s.
6. **Tránh tai thỏ / notch:** HUD bám theo `Screen.safeArea`.
7. **Khoá màn ngang** (Landscape Left + Right). Trong Player Settings hiện đang để *Auto Rotation*, cần đổi lại.

### 7.3 Không quảng cáo: hệ quả thiết kế

- Không có nút “x2 thu nhập” hay “tăng tốc” nào trên HUD. Toàn bộ tiến trình đến từ **vận hành**, nên các chỉ số ở mục 6 được cân trực tiếp cho lối chơi thuần.
- Thay cho quảng cáo thưởng: **mốc doanh thu** (mục 6.6) và **thưởng cao điểm** (phục vụ tốt trong đợt đông khách để nhận hệ số ×1.5).

### 7.4 Hiệu năng mobile

- Mỗi anim nhân vật có 50–105 frame, và có 10 khách. Cần **Sprite Atlas**, nén **ASTC**, và **lấy 1/2 số frame** (anim vẫn mượt ở 30fps) để giảm bộ nhớ.
- Hình món 480×480 nên thu về **128–192px** khi import.
- Giới hạn khoảng 30 nhân vật cùng lúc trên màn hình. Khách ở ngoài camera vẫn được tính logic nhưng không vẽ.

---

## 8. Song ngữ / Localization

- Dùng **Unity Localization** (String Table). Mỗi chuỗi có **key** chung, ví dụ `dish.cookie`, `ui.upgrade`, `warn.kitchen_jam`.
- Lần đầu mở game, ngôn ngữ **tự chọn theo máy**. Có thể đổi trong Cài đặt bằng nút **VI | EN**, và đổi ngay không cần tải lại.
- **Font TextMeshPro** phải có đủ dấu tiếng Việt (gợi ý: *Baloo 2* hoặc *Nunito*). Cần tạo font atlas có bảng ký tự tiếng Việt.
- **Bố cục chịu được độ dài khác nhau:** tiếng Việt thường dài hơn tiếng Anh 20–30%. Nút dùng 9-slice co giãn (`GreenBtn_Left/Mid/Right`), chữ có auto-size trong giới hạn.
- Số rút gọn **K / M / B** dùng chung cho cả 2 ngôn ngữ, tiền là icon 💰 (`MoneyIcon`) chứ không phải ký hiệu “đ” hay “$”.

Ví dụ bảng chuỗi:

| Key | VI | EN |
|-----|----|----|
| `zone.line` | Dây chuyền | Pastry Line |
| `zone.kitchen` | Bếp | Kitchen |
| `zone.hall` | Sảnh | Dining Hall |
| `ui.upgrade` | Nâng cấp | Upgrade |
| `ui.hire` | Thuê | Hire |
| `res.supplies` | Nguyên liệu | Supplies |
| `warn.supplies_low` | Sắp hết nguyên liệu! | Supplies running low! |
| `report.bottleneck` | Nút thắt | Bottleneck |
| `rush.incoming` | Cao điểm sau {0} | Rush in {0} |
| `milestone.next` | Còn {0} tới mốc {1} | {0} to {1} |
| `lb.total_revenue` | Tổng doanh thu | Total Revenue |
| `cuisine.vn` | Món Việt | Vietnamese |
| `cuisine.west` | Món Âu | Western |
| `dish.pho` | Phở | Phở *(giữ nguyên)* |
| `dish.banhmi` | Bánh mì | Bánh mì *(giữ nguyên)* |
| `dish.comtam` | Cơm tấm | Cơm tấm *(giữ nguyên)* |
| `dish.fried_egg` | Trứng ốp la | Fried Egg |

---

## 9. Bước tiếp theo

1. **Prototype xám:** 1 xe tải → 1 máy bánh → 1 bếp → 2 bàn, chỉ dùng hình khối, để kiểm chứng dòng chảy và nút thắt.
2. **Ghép asset** theo mục 3 và 4 vào scene, thêm HUD tối giản và bảng chuỗi VI/EN.
3. **Bảng cân bằng** (ScriptableObject) theo mục 5 và 6, rồi chơi thử theo nhịp ở mục 6.4.
4. **Làm chỉn chu:** hiệu ứng phản hồi, onboarding, mốc doanh thu, âm thanh.
5. **Sau cùng:** nối bảng xếp hạng (Google Play Games / Game Center).

**Đã chốt:** mobile màn ngang, không quảng cáo, thực đơn chia Món Việt / Món Âu, chơi liên tục (cao điểm mỗi 3 phút), tiến trình theo mốc doanh thu, chỉ dùng hình món có sẵn.

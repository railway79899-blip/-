# Taiwan Rail Sim All-in-One (Unity)

把 `unity/Scripts/TaiwanRailSimAllInOne.cs` 掛到列車物件，即可使用單腳本版本的台灣鐵路模擬器原型。

## 包含功能
- Waypoint 路線循跡
- 紅黃綠號誌限速與紅燈強制停車
- ATP/ATS 超速警示與強制制動
- 站點停靠（每圈一次可選）
- 第三人稱/駕駛艙鏡頭切換（預設 `C`）
- HUD 顯示速度/限速/模式/號誌/ATP/停站
- EMU800 / PP 簡化牽引曲線

## 快速設定
1. 建立 Train 物件並掛上腳本。
2. 在軌道放置空物件作為 Waypoints，依序拖入 `waypoints`。
3. 設定 `signalBlocks`（Green/Yellow/Red）。
4. 設定 `stations`（站名、waypoint index、停靠秒數）。
5. 指定 `thirdPersonCamera`、`cabCamera`。
6. Canvas 建立 Text 後對應綁定 HUD 欄位。

## 控制鍵
- `W`：牽引（解除常用煞車）
- `S`：切換常用煞車
- `Space`：緊急煞車
- `R`：解除緊急煞車
- `C`：切換鏡頭

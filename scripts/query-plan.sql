-- 第 8 階段：量 API 那句查詢的成本（加索引前後各跑一次比較）
--
-- 看兩個地方：
--   1) 「訊息」分頁：logical reads ＝ 翻了幾頁（1 頁 8 KB），不管冷熱都一樣，最適合比較
--   2) 執行計畫：Clustered Index Scan（整張表翻一遍）還是 Index Seek（直接跳到那一段）

USE CoffeeShopApi;
SET STATISTICS IO ON;    -- 在「訊息」顯示讀了幾頁
SET STATISTICS TIME ON;  -- 在「訊息」顯示花了多少 ms（參考用）

-- 跟 API 產生的 SQL 一樣：2025 年 3 月的 VIP 訂單，最新 100 筆
SELECT TOP (100)
    o.Id, o.MenuItemId, m.Name, o.Quantity, o.IsVip,
    o.UnitPrice, o.TotalPrice, o.EarnedPoints, o.CreatedAt
FROM Orders AS o
INNER JOIN MenuItems AS m ON o.MenuItemId = m.Id
WHERE o.CreatedAt >= '2025-03-01'
  AND o.CreatedAt <  '2025-04-01'
  AND o.IsVip = 1
ORDER BY o.CreatedAt DESC;

SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;

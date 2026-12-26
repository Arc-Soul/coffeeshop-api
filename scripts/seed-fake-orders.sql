-- 第 8 階段：塞 10 萬筆假訂單，用來觀察「資料量大、沒有索引」時的查詢效能
--
-- 假訂單的時間全部落在 2025 年；真的訂單是 2026-12 之後才有的。
-- 練習完要清掉假資料：
--   DELETE FROM Orders WHERE CreatedAt < '2026-01-01';

USE CoffeeShopApi;
SET NOCOUNT ON;

DROP TABLE IF EXISTS #Fake;

-- 1) 先產生 10 萬組隨機值，存進暫存表
--    （NEWID() 每次呼叫都不同，先存起來，後面算金額時才會用到同一組值）
WITH n AS (
    SELECT TOP (100000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
SELECT
    ABS(CHECKSUM(NEWID())) % 5 + 1                                AS MenuItemId,  -- 1～5
    ABS(CHECKSUM(NEWID())) % 10 + 1                               AS Quantity,    -- 1～10 杯
    CAST(CASE WHEN ABS(CHECKSUM(NEWID())) % 10 < 3 THEN 1 ELSE 0 END AS bit) AS IsVip, -- 約 30% VIP
    DATEADD(SECOND, ABS(CHECKSUM(NEWID())) % 31536000,
            CAST('2025-01-01' AS datetime2))                      AS CreatedAt    -- 2025 年內隨機
INTO #Fake
FROM n;

-- 2) 照 OrderService 的規則算金額，寫進 Orders
--    VIP 打 8 折、四捨五入到整數；VIP 每 100 元 1 點，捨去
INSERT INTO Orders (MenuItemId, Quantity, IsVip, UnitPrice, TotalPrice, EarnedPoints, CreatedAt)
SELECT
    f.MenuItemId,
    f.Quantity,
    f.IsVip,
    m.Price,
    t.Total,
    CASE WHEN f.IsVip = 1 THEN FLOOR(t.Total / 100) ELSE 0 END,
    f.CreatedAt
FROM #Fake f
JOIN MenuItems m ON m.Id = f.MenuItemId
CROSS APPLY (
    SELECT CASE WHEN f.IsVip = 1
                THEN ROUND(m.Price * f.Quantity * 0.8, 0)
                ELSE m.Price * f.Quantity
           END AS Total
) t;

DROP TABLE #Fake;

-- 3) 確認結果
SELECT COUNT(*) AS 總訂單數 FROM Orders;
SELECT YEAR(CreatedAt) AS 年份, COUNT(*) AS 筆數 FROM Orders GROUP BY YEAR(CreatedAt);

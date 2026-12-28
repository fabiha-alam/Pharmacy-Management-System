IF COL_LENGTH('dbo.Sales', 'DeliveryAddress') IS NULL
BEGIN
    ALTER TABLE dbo.Sales
    ADD DeliveryAddress NVARCHAR(500) NULL;
END
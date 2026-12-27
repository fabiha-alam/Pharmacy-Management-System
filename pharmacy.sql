IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE Users (
    UserId INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    Role NVARCHAR(30) NOT NULL
);

IF OBJECT_ID(N'dbo.Medicines', N'U') IS NULL
CREATE TABLE Medicines (
    MedicineId INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(120) NOT NULL,
    GenericName NVARCHAR(120) NULL,
    Category NVARCHAR(60) NULL,
    UnitPrice DECIMAL(10,2) NOT NULL,
    StockQuantity INT NOT NULL,
    ExpiryDate DATE NOT NULL,
    CreatedAt DATETIME2(7) NOT NULL DEFAULT SYSDATETIME()
);

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
CREATE TABLE Suppliers (
    SupplierId INT IDENTITY(1,1) PRIMARY KEY,
    CompanyName NVARCHAR(150) NOT NULL,
    ContactPerson NVARCHAR(100) NULL,
    Phone NVARCHAR(30) NULL,
    Email NVARCHAR(100) NULL,
    Address NVARCHAR(255) NULL
);

IF OBJECT_ID(N'dbo.Purchases', N'U') IS NULL
CREATE TABLE Purchases (
    PurchaseId INT IDENTITY(1,1) PRIMARY KEY,
    SupplierId INT NOT NULL FOREIGN KEY REFERENCES Suppliers(SupplierId),
    UserId INT NOT NULL FOREIGN KEY REFERENCES Users(UserId),
    TotalCost DECIMAL(12,2) NOT NULL
);

IF OBJECT_ID(N'dbo.PurchaseItems', N'U') IS NULL
CREATE TABLE PurchaseItems (
    PurchaseItemId INT IDENTITY(1,1) PRIMARY KEY,
    PurchaseId INT NOT NULL FOREIGN KEY REFERENCES Purchases(PurchaseId),
    MedicineId INT NOT NULL FOREIGN KEY REFERENCES Medicines(MedicineId),
    Quantity INT NOT NULL,
    BuyPrice DECIMAL(10,2) NOT NULL
);

IF OBJECT_ID(N'dbo.Sales', N'U') IS NULL
CREATE TABLE Sales (
    SaleId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL FOREIGN KEY REFERENCES Users(UserId),
    CustomerName NVARCHAR(120) NULL,
    TotalAmount DECIMAL(12,2) NOT NULL
);

IF OBJECT_ID(N'dbo.SaleItems', N'U') IS NULL
CREATE TABLE SaleItems (
    SaleItemId INT IDENTITY(1,1) PRIMARY KEY,
    SaleId INT NOT NULL FOREIGN KEY REFERENCES Sales(SaleId),
    MedicineId INT NOT NULL FOREIGN KEY REFERENCES Medicines(MedicineId),
    Quantity INT NOT NULL,
    UnitPrice DECIMAL(10,2) NOT NULL
);

IF NOT EXISTS (SELECT 1 FROM Users WHERE Email = 'pharmacist1')
INSERT INTO Users (FullName, Email, PasswordHash, Role) VALUES
('Nusrat Jahan', 'pharmacist1', 'hash_pass_201', 'Pharmacist'),
('Tanvir Ahmed', 'pharmacist2', 'hash_pass_202', 'Pharmacist'),
('Farhana Yasmin', 'cashier1', 'hash_pass_203', 'Cashier'),
('Mahmudul Hasan', 'manager1', 'hash_pass_204', 'Manager');

INSERT INTO Medicines (Name, GenericName, Category, UnitPrice, StockQuantity, ExpiryDate) VALUES
('Napa Extend 665mg', 'Paracetamol', 'Analgesic', 2.50, 200, '2027-06-30'),
('Seclo 20mg', 'Omeprazole', 'Antacid', 7.00, 150, '2027-09-15'),
('Azithro 500mg', 'Azithromycin', 'Antibiotic', 35.00, 80, '2027-04-20'),
('Monas 10mg', 'Montelukast', 'Antihistamine', 17.50, 120, '2028-01-10'),
('Sergel 20mg', 'Esomeprazole', 'Antacid', 7.50, 180, '2027-11-25');

INSERT INTO Suppliers (CompanyName, ContactPerson, Phone, Email, Address) VALUES
('Square Pharmaceuticals', 'Kamrul Islam', '01711000002', 'kamrul@square.test', 'Kaliakoir, Gazipur'),
('Incepta Pharmaceuticals', 'Shafiqul Alam', '01711000003', 'shafiq@incepta.test', 'Savar, Dhaka'),
('Renata Limited', 'Mizanur Rahman', '01711000004', 'mizan@renata.test', 'Mirpur, Dhaka'),
('ACI Pharmaceuticals', 'Farida Begum', '01711000005', 'farida@aci.test', 'Tejgaon, Dhaka'),
('Healthcare Pharmaceuticals', 'Tariq Aziz', '01711000006', 'tariq@healthcare.test', 'Rajendrapur, Gazipur');

INSERT INTO Purchases (SupplierId, UserId, TotalCost) VALUES
(1, 1, 450.00),
(2, 1, 900.00),
(3, 4, 2400.00),
(4, 1, 1800.00),
(5, 4, 1100.00);

INSERT INTO PurchaseItems (PurchaseId, MedicineId, Quantity, BuyPrice) VALUES
(1, 1, 200, 2.25),
(2, 2, 150, 6.00),
(3, 3, 80, 30.00),
(4, 4, 120, 15.00),
(5, 5, 180, 6.10);

INSERT INTO Sales (UserId, CustomerName, TotalAmount) VALUES
(3, 'Rashed Khan', 25.00),
(3, 'Sadia Afrin', 70.00),
(1, 'Imran Hossain', 105.00),
(3, 'Nabila Karim', 52.50),
(1, 'Arifur Rahman', 37.50);

INSERT INTO SaleItems (SaleId, MedicineId, Quantity, UnitPrice) VALUES
(1, 1, 10, 2.50),
(2, 2, 10, 7.00),
(3, 3, 3, 35.00),
(4, 4, 3, 17.50),
(5, 5, 5, 7.50);

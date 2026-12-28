USE PharmacyManagement;

SELECT FullName, Username, Role
FROM Users
WHERE Role = 'Manager';
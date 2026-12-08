
const sql = require('mssql');
const config = {
  server: 'localhost\\SQLEXPRESS',
  database: "Pharmacy_Management",

  options: {
    trustedConnection: true,
    encrypt: false,
    trustServerCertificate: true,
  },
};

sql
  .connect(config)
  .then(() => console.log("Connected"))
  .catch((err) => console.log(err));
const express = require('express');

const app = express();

// Middleware
app.use(express.urlencoded({ extended: true }));

// Set EJS as view engine
app.set('view engine', 'ejs');

// Home route
app.get('/', (req, res) => {
    res.send('Home Page');
});

// Login page
app.get('/login', (req, res) => {
    res.render('login');
});

// Login authentication
app.post('/login', (req, res) => {
    const { username, password } = req.body;

    if (username === 'admin' && password === 'password') {
        res.send('Login successful');
    } else {
        res.send('Login failed');
    }
});
app.get('/signup', (req, res) => {
    res.render('signup');
});

app.post('/signup', (req, res) => {
    const { username, email, password } = req.body;
    
    res.send('Signup successful');
});
// Start server
app.listen(3000, () => {
    console.log('Server is running on port 3000');
});


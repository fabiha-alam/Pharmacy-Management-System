require('dotenv').config();
const sql = require('mssql/msnodesqlv8');

const config = {
  connectionString:
    'Driver={ODBC Driver 17 for SQL Server};Server=localhost\\SQLEXPRESS;Database=PharmacyManagement;Trusted_Connection=Yes;TrustServerCertificate=Yes;',
  driver: 'msnodesqlv8',
};

sql
  .connect(config)
  .then(() => console.log('Connected to SQL Server'))
  .catch((err) => console.log('DB Connection Error:', err));

const express = require('express');
const path = require('node:path');

const app = express();
const frontendPath = path.join(__dirname, 'PharmacyManagementFrontend');
app.set('views', path.join(frontendPath, 'Views'));
app.set('view engine', 'ejs');
app.use('/style', express.static(path.join(frontendPath, 'style')));
app.use('/assets', express.static(path.join(frontendPath, 'assets')));
app.use(express.urlencoded({ extended: false, limit: '16kb' }));

const backendUrl = process.env.ASPNET_BACKEND_URL || 'http://localhost:8080';

function requestBackend(route, options) {
  return fetch(new URL(route, backendUrl), {
    redirect: 'manual',
    signal: AbortSignal.timeout(8000),
    ...options,
  });
}

function antiforgeryToken(html) {
  return html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/)?.[1] || '';
}

function authForm(page, fields) {
  const route = page === 'login' ? '/Auth/Login' : '/Auth/Signup';

  app.all('/' + page, async (req, res, next) => {
    if (req.method !== 'GET' && req.method !== 'HEAD' && req.method !== 'POST') {
      return next();
    }

    const posted = req.method === 'POST';
    const values = Object.fromEntries(fields.map((field) => [
      field, typeof req.body?.[field] === 'string' ? req.body[field] : '',
    ]));
    const view = { email: values.Email, name: values.Name, token: '', messages: [], success: false };
    res.set('Cache-Control', 'no-store');

    try {
      const verificationToken = typeof req.body?.__RequestVerificationToken === 'string'
        ? req.body.__RequestVerificationToken : '';
      const body = new URLSearchParams({
        ...values,
        __RequestVerificationToken: verificationToken,
      });
      const cookie = (req.headers.cookie || '').split(/;\s*/)
        .filter((value) => value.startsWith('.AspNetCore.Antiforgery.')).join('; ');
      const response = await requestBackend(route, posted ? {
        method: 'POST',
        body,
        headers: { cookie },
      } : {});

      if (response.status === 400 && posted) {
        return res.status(400).render(page, {
          ...view,
          messages: ['Your form expired. Reload this page and try again.'],
        });
      }
      if (!response.ok) throw new Error('ASP.NET form request failed');

      for (const cookieHeader of response.headers.getSetCookie()) {
        res.append('Set-Cookie', cookieHeader);
      }
      const html = await response.text();
      view.token = antiforgeryToken(html);
      if (!view.token) throw new Error('ASP.NET form token is missing');

      if (posted) {
        const feedback = /<(?:span|p)[^>]*class="[^"]*\b(?:field-validation-error|text-danger|text-success)\b[^"]*"[^>]*>\s*([^<>]+?)\s*<\/(?:span|p)>/g;
        view.messages = [...new Set(Array.from(html.matchAll(feedback), (match) => match[1].trim()))];
        view.success = /class="[^"]*\btext-success\b/.test(html);
        if (!view.messages.length) {
          view.messages.push('The server returned the form without confirming success.');
        }
      }

      res.render(page, view);
    } catch {
      res.status(502).render(page, { ...view, messages: ['The form service is unavailable. Try again shortly.'] });
    }
  });
}

app.get('/', (req, res) => res.render('home'));
app.get('/about', (req, res) => res.render('about'));
app.get('/dashboard', async (req, res) => {
  try {
    const response = await requestBackend('/Home/Dashboard');
    await response.body?.cancel();
    res.status(response.ok ? 200 : 502).render('dashboard', { available: response.ok });
  } catch {
    res.status(502).render('dashboard', { available: false });
  }
});

authForm('login', ['Email', 'Password']);
authForm('signup', ['Name', 'Email', 'Password', 'ConfirmPassword']);

app.listen(3000, () => {
  console.log('Server is running on port 3000');
});
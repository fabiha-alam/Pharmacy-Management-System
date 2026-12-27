require('dotenv').config();
const express = require('express');
const fs = require('node:fs');
const path = require('node:path');

const app = express();
const frontendPath = path.join(__dirname, 'PharmacyManagementFrontend');

// ব্যাকএন্ডের www/root ফোল্ডারের পাথ
const backendRootCandidates = [
  path.join(__dirname, '..', 'pharmacy-management-backend', 'www', 'root'),
  path.join(__dirname, '..', 'pharmacy-management-backend', 'wwwroot'),
  path.join(__dirname, 'pharmacy-management-backend', 'www', 'root'),
  path.join(__dirname, 'pharmacy-management-backend', 'wwwroot'),
];

const resolvedBackendPublicPath =
  backendRootCandidates.find((candidate) => fs.existsSync(candidate)) ||
  backendRootCandidates[0];

app.set('views', path.join(frontendPath, 'Views'));
app.set('view engine', 'ejs');
app.use('/style', express.static(path.join(frontendPath, 'style')));
app.use('/assets', express.static(path.join(frontendPath, 'assets')));
app.use('/assets', express.static(resolvedBackendPublicPath));
app.use(express.urlencoded({ extended: false, limit: '32kb' }));

const backendUrl = process.env.ASPNET_BACKEND_URL || 'http://localhost:8080';
const backendTimeoutMs = Number(process.env.BACKEND_TIMEOUT_MS || 20000);

function requestBackend(route, options = {}) {
  const target = new URL(route, backendUrl);
  return fetch(target, {
    redirect: 'manual',
    signal: AbortSignal.timeout(backendTimeoutMs),
    ...options,
  });
}

function normalizeCookieForFrontend(cookieHeader) {
  // ASP.NET-এর Domain/Path/Secure attributes লোকাল http://localhost:3000-এ ব্লক হতে পারে
  return cookieHeader
    .replace(/;\s*domain=[^;]*/gi, '')
    .replace(/;\s*path=[^;]*/gi, '; Path=/')
    .replace(/;\s*samesite=(none|strict)/gi, '; SameSite=Lax')
    .replace(/;\s*secure(?=\s*(?:;|$))/gi, '');
}

function forwardSetCookies(response, res) {
  const cookies =
    typeof response.headers.getSetCookie === 'function'
      ? response.headers.getSetCookie()
      : [];

  for (const cookieHeader of cookies) {
    res.append('Set-Cookie', normalizeCookieForFrontend(cookieHeader));
  }
}

function mapBackendLocationToFrontend(locationHeader) {
  if (!locationHeader) {
    return '/dashboard';
  }

  try {
    const targetUrl = new URL(locationHeader, backendUrl);
    const pathname = targetUrl.pathname.toLowerCase();

    if (pathname.includes('/dashboard')) {
      return `/dashboard${targetUrl.search}`;
    }
    if (pathname === '/' || pathname.includes('/home')) {
      return '/';
    }
    if (pathname.includes('/auth/login') || pathname.endsWith('/login')) {
      return `/login${targetUrl.search}`;
    }
    if (
      pathname.includes('/auth/signup') ||
      pathname.includes('/signup') ||
      pathname.includes('/register')
    ) {
      return '/signup';
    }

    return '/dashboard';
  } catch {
    return '/dashboard';
  }
}

function antiforgeryToken(html) {
  return (
    html.match(/name="__RequestVerificationToken"[^>]*value="([^"]+)"/i)?.[1] ||
    html.match(/value="([^"]+)"[^>]*name="__RequestVerificationToken"/i)?.[1] ||
    ''
  );
}

function extractValidationMessages(html) {
  const feedback =
    /<(?:span|p|div|li)[^>]*class="[^"]*\b(?:field-validation-error|text-danger|text-success|validation-summary-errors)\b[^"]*"[^>]*>([\s\S]*?)<\/(?:span|p|div|li)>/gi;

  const messages = [];
  for (const match of html.matchAll(feedback)) {
    const text = match[1].replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ').trim();
    if (text) {
      if (/database error/i.test(text)) {
        messages.push('The account service could not connect to the database. Please try again shortly.');
      } else if (!/account created successfully/i.test(text)) {
        messages.push(text);
      }
    }
  }
  return [...new Set(messages)];
}

function frontendAuthErrorMessage(error) {
  if (!error) {
    return 'Authentication is temporarily unavailable.';
  }

  const text = String(error).toLowerCase();
  if (text.includes('database') || text.includes('sql')) {
    return 'Database connection issue. Please try again shortly.';
  }
  return 'Authentication service is temporarily unavailable.';
}

function authForm(page, fields) {
  const backendRoute = page === 'login' ? '/Auth/Login' : '/Auth/Signup';
  const frontendRoute = `/${page}`;

  app.all(frontendRoute, async (req, res, next) => {
    if (req.method !== 'GET' && req.method !== 'HEAD' && req.method !== 'POST') {
      return next();
    }

    const posted = req.method === 'POST';
    const values = Object.fromEntries(
      fields.map((field) => [
        field,
        typeof req.body?.[field] === 'string' ? req.body[field] : '',
      ])
    );

    const view = {
      email: values.Email || '',
      name: values.Name || '',
      role: values.Role || 'Cashier',
      token: '',
      messages: [],
      success: false,
      signupSuccessFlag: page === 'login' && req.query.signup === 'success',
    };

    res.set('Cache-Control', 'no-store');

    try {
      const incomingCookie = req.headers.cookie || '';

      if (posted) {
        const verificationToken =
          typeof req.body?.__RequestVerificationToken === 'string'
            ? req.body.__RequestVerificationToken
            : '';

        const body = new URLSearchParams({
          ...values,
          ...(verificationToken
            ? { __RequestVerificationToken: verificationToken }
            : {}),
        });

        const postResponse = await requestBackend(backendRoute, {
          method: 'POST',
          body,
          headers: {
            ...(incomingCookie ? { cookie: incomingCookie } : {}),
            'content-type': 'application/x-www-form-urlencoded',
          },
        });

        forwardSetCookies(postResponse, res);

        if (postResponse.status === 400) {
          await postResponse.body?.cancel();
          return res.status(400).render(page, {
            ...view,
            messages: ['Your form expired. Reload this page and try again.'],
          });
        }

        if (postResponse.status >= 300 && postResponse.status < 400) {
          await postResponse.body?.cancel();
          const location = postResponse.headers.get('location');
          const nextPath = mapBackendLocationToFrontend(location);

          return res.redirect(302, nextPath === frontendRoute ? '/dashboard' : nextPath);
        }

        if (!postResponse.ok) {
          throw new Error(`ASP.NET POST failed with status ${postResponse.status}`);
        }

        const html = await postResponse.text();
        view.token = antiforgeryToken(html);
        view.messages = extractValidationMessages(html);
        view.success = /class="[^"]*\btext-success\b/i.test(html);

        if (!view.messages.length && !view.token) {
          throw new Error('Unexpected response from ASP.NET POST');
        }
        if (!view.messages.length) {
          view.messages.push('The server returned the form without confirming success.');
        }

        return res.render(page, view);
      }

      const getResponse = await requestBackend(backendRoute, {
        method: 'GET',
        headers: incomingCookie ? { cookie: incomingCookie } : {},
      });

      forwardSetCookies(getResponse, res);

      if (!getResponse.ok) {
        throw new Error(`ASP.NET GET failed with status ${getResponse.status}`);
      }

      const html = await getResponse.text();
      view.token = antiforgeryToken(html);
      if (!view.token) {
        throw new Error('ASP.NET form token is missing');
      }

      return res.render(page, view);
    } catch (err) {
      console.error(`Auth route error (${frontendRoute}):`, err);
      return res.status(502).render(page, {
        ...view,
        messages: [frontendAuthErrorMessage(err.message)],
      });
    }
  });
}

app.get('/', (req, res) => res.render('home'));
app.get('/about', (req, res) => res.render('about'));

app.get(['/privacy', '/privacy-policy'], (req, res) => {
  res.render('privacy');
});

function externalAuthRoute(provider) {
  app.get(`/auth/${provider}`, async (req, res) => {
    try {
      const incomingCookie = req.headers.cookie || '';
      const response = await requestBackend(
        provider === 'google' ? '/Auth/GoogleLogin' : '/Auth/FacebookLogin',
        {
          method: 'GET',
          headers: incomingCookie ? { cookie: incomingCookie } : {},
        }
      );

      forwardSetCookies(response, res);
      await response.body?.cancel();

      if (response.status >= 300 && response.status < 400) {
        const location = response.headers.get('location');
        return res.redirect(302, location ? new URL(location, backendUrl).toString() : '/login');
      }

      return res.status(502).redirect('/login');
    } catch (err) {
      console.error(`${provider} authentication error:`, err);
      return res.status(502).render('login', {
        email: '',
        name: '',
        token: '',
        messages: ['External sign-in is unavailable. Try again shortly.'],
        success: false,
        signupSuccessFlag: false,
      });
    }
  });
}

externalAuthRoute('google');
externalAuthRoute('facebook');

app.post('/logout', async (req, res) => {
  try {
    const incomingCookie = req.headers.cookie || '';
    const response = await requestBackend('/Auth/Logout', {
      method: 'POST',
      headers: incomingCookie ? { cookie: incomingCookie } : {},
    });

    forwardSetCookies(response, res);
    await response.body?.cancel();
    return res.redirect(302, '/login');
  } catch (err) {
    console.error('Logout error:', err);
    return res.redirect(302, '/login');
  }
});

app.get('/dashboard', async (req, res) => {
  try {
    const incomingCookie = req.headers.cookie || '';
    const response = await requestBackend('/Home/DashboardData', {
      method: 'GET',
      headers: incomingCookie ? { cookie: incomingCookie } : {},
    });

    forwardSetCookies(response, res);

    if (response.status >= 300 && response.status < 400) {
      const location = response.headers.get('location');
      return res.redirect(302, mapBackendLocationToFrontend(location));
    }

    if (response.status === 401) {
      return res.redirect(302, '/login');
    }
    if (response.status === 403) {
      await response.body?.cancel();
      return res.redirect(302, '/login?access=denied');
    }

    let data = null;
    if (response.ok) {
      data = await response.json();
    } else {
      await response.body?.cancel();
    }

    const status = response.ok ? 200 : response.status === 401 ? 401 : 200;
    return res.status(status).render('dashboard', {
      available: response.ok,
      adminData: data,
      loginSuccess: req.query.login === 'success',
    });
  } catch (err) {
    console.error('Dashboard error:', err);
    return res.status(200).render('dashboard', {
      available: false,
      adminData: null,
      loginSuccess: req.query.login === 'success',
    });
  }
});

authForm('login', ['Email', 'Password', 'Role']);
authForm('signup', ['Name', 'Email', 'Password', 'ConfirmPassword', 'Role']);

app.use((req, res) => {
  res.status(404).render('home', {
    notFound: true,
  });
});

const port = Number(process.env.PORT || 3000);
const server = app.listen(port, () => {
  console.log(`Server is running on port ${port}`);
});

process.on('SIGINT', async () => {
  server.close();
  process.exit(0);
});
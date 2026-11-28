# ExamSystem.WebUI

Vanilla HTML + Bootstrap frontend for the ExamSystem.Api

## Structure

- `index.html` - Login page
- `dashboard.html` - Role-based dashboard
- `student/` - Student pages
- `teacher/` - Teacher pages
- `admin.html`, `teacher.html` - Admin and teacher pages
- `css/` - Stylesheets
- `js/` - JavaScript files
  - `api.js` - API helper functions
  - `auth.js` - Authentication logic
  - `app.js` - Global app logic

## Setup

1. Start the API (see the root `README.md`)
2. Update `API_BASE_URL` in `js/api.js` if the API runs elsewhere
3. Open `index.html` in a browser (directly or via any static web server)

## Security notes

- All server data rendered via `innerHTML` must go through `escapeHtml()` (`js/app.js`).
- Role checks in the UI are only for navigation; the API enforces all permissions.

## Features

- Login/Registration
- Role-based access (student/teacher/admin/superadmin)
- Exam management
- Question creation
- Exam attempts
- Answer submission and grading

## No Build Required

Just open in a browser and go!

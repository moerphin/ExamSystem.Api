// Authentication functions
// Megjegyzés: a frontend szerepkör-ellenőrzése csak kényelmi funkció (átirányítás);
// a tényleges jogosultságot mindig a szerver ellenőrzi.

function getCurrentUser() {
    const userJson = localStorage.getItem('user');
    if (!userJson) return null;
    try {
        return JSON.parse(userJson);
    } catch {
        return null;
    }
}

function getToken() {
    return localStorage.getItem('token');
}

function isLoggedIn() {
    return !!(localStorage.getItem('token') && getCurrentUser());
}

function getCurrentRole() {
    const user = getCurrentUser();
    return user ? user.role : null;
}

function getCurrentUserId() {
    const user = getCurrentUser();
    return user ? user.userId : null;
}

// Sikertelen belépésnél a szerver üzenetével dob hibát (pl. "A fiók még nincs aktiválva.")
async function login(email, password) {
    const response = await authApi.login(email, password);

    localStorage.setItem('token', response.token);
    localStorage.setItem('user', JSON.stringify({
        userId: response.userId,
        role: response.role,
        name: response.name
    }));

    return true;
}

async function register(name, email, password) {
    await authApi.register(name, email, password);
    return true;
}

function logout() {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
    window.location.href = appUrl('index.html');
}

function requireLogin() {
    if (!isLoggedIn()) {
        window.location.href = appUrl('index.html');
        return false;
    }
    return true;
}

function requireRole(...roles) {
    if (!requireLogin()) return false;

    if (!roles.includes(getCurrentRole())) {
        window.location.href = appUrl('dashboard.html');
        return false;
    }

    return true;
}

// Auto-redirect if already logged in
function redirectIfLoggedIn() {
    if (isLoggedIn()) {
        window.location.href = appUrl('dashboard.html');
    }
}

// Format role name for display
function formatRole(role) {
    // a diák / tanár megnevezése a beállított terminológiából jön (pl. Tanuló / Oktató)
    const roleMap = {
        'student': t('Student'),
        'teacher': t('Teacher'),
        'admin': 'Admin',
        'superadmin': 'Szuperadmin'
    };
    return roleMap[role] || role;
}

function formatStatus(status) {
    const statusMap = {
        'in_progress': 'Folyamatban',
        'submitted': 'Beadva, javításra vár',
        'graded': 'Értékelve'
    };
    return statusMap[status] || status;
}

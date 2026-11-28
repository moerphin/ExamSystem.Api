// Global app utilities

// HTML-escape: MINDEN szerverről jövő szöveget ezen keresztül kell innerHTML-be tenni (XSS ellen)
function escapeHtml(value) {
    if (value === null || value === undefined) return '';
    return String(value)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

function showAlert(message, type = 'info') {
    const alertContainer = document.getElementById('alertContainer');
    if (!alertContainer) return;

    const alert = document.createElement('div');
    alert.className = `alert alert-${type} alert-dismissible fade show`;
    alert.setAttribute('role', 'alert');
    alert.textContent = message;

    const closeBtn = document.createElement('button');
    closeBtn.type = 'button';
    closeBtn.className = 'btn-close';
    closeBtn.setAttribute('data-bs-dismiss', 'alert');
    alert.appendChild(closeBtn);

    alertContainer.appendChild(alert);
    setTimeout(() => alert.remove(), 5000);
}

function formatDate(dateString) {
    return dateString ? new Date(dateString).toLocaleString('hu-HU') : '-';
}

function formatTime(dateString) {
    return dateString ? new Date(dateString).toLocaleTimeString('hu-HU') : '-';
}

// UTC ISO időpontból a <input type="datetime-local"> által várt helyi formátum
function toLocalInputValue(dateString) {
    const d = new Date(dateString);
    const pad = (n) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function showLoading(elementId) {
    const element = document.getElementById(elementId);
    if (element) {
        element.innerHTML = '<div class="spinner-border" role="status"><span class="visually-hidden">Töltés...</span></div>';
    }
}

function handleError(error, defaultMessage = 'Hiba történt') {
    console.error(error);
    showAlert((error && error.message) || defaultMessage, 'danger');
}

// Navbar update
function updateNavbar() {
    const user = getCurrentUser();
    const navbarUser = document.getElementById('navbarUser');
    const navbarRole = document.getElementById('navbarRole');

    if (user && navbarUser) navbarUser.textContent = user.name || `#${user.userId}`;
    if (user && navbarRole) navbarRole.textContent = formatRole(user.role);
}

document.addEventListener('DOMContentLoaded', () => {
    updateNavbar();
});

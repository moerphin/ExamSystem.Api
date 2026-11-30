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
    // legfeljebb 3 értesítés látszik egyszerre, a legrégebbi eltűnik
    while (alertContainer.children.length > 3) alertContainer.firstElementChild.remove();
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

// ---------------------------------------------------------
// Megnevezések (iskolai / vállalati) – a superadmin állítja, minden felületre hat.
// A legutóbbi értékek a localStorage-ban vannak (azonnal használhatók a rendereléskor);
// betöltéskor frissítjük a szerverről, és ha változtak, az oldal egyszer újratölt.
// ---------------------------------------------------------
const DEFAULT_TERMS = {
    Subject: 'Tantárgy', SubjectPlural: 'Tantárgyak',
    OrganizationUnit: 'Osztály', OrganizationUnitPlural: 'Osztályok',
    Teacher: 'Tanár', TeacherPlural: 'Tanárok',
    Student: 'Diák', StudentPlural: 'Diákok'
};

function getTerms() {
    try {
        return { ...DEFAULT_TERMS, ...JSON.parse(localStorage.getItem('terms') || '{}') };
    } catch {
        return { ...DEFAULT_TERMS };
    }
}

// t('Subject') → „Tantárgy”, t('Subject', true) → „tantárgy” (mondat közepére)
function t(key, lower = false) {
    const value = getTerms()[key] || key;
    return lower ? value.charAt(0).toLocaleLowerCase('hu-HU') + value.slice(1) : value;
}

// <span data-term="Subject"></span>, kisbetűs: <span data-term="Subject" data-term-lower></span>
function applyTerms(root = document) {
    root.querySelectorAll('[data-term]').forEach(el => {
        el.textContent = t(el.dataset.term, el.hasAttribute('data-term-lower'));
    });
    root.querySelectorAll('[data-term-placeholder]').forEach(el => {
        el.placeholder = el.dataset.termPlaceholder.replace(/\{(\w+)(!)?\}/g, (_, key, low) => t(key, !!low));
    });
}

async function refreshTerms() {
    try {
        const response = await settingsApi.terminology();
        const fresh = JSON.stringify(response.terms);
        if (fresh !== localStorage.getItem('terms')) {
            const hadCache = localStorage.getItem('terms') !== null;
            localStorage.setItem('terms', fresh);
            const changed = JSON.stringify({ ...DEFAULT_TERMS, ...response.terms }) !== JSON.stringify(DEFAULT_TERMS);
            // csak akkor töltünk újra, ha a már kirajzolt szövegek ténylegesen mások lettek
            if (hadCache || changed) location.reload();
        }
    } catch {
        // a szerver nem elérhető: maradnak a tárolt / alap megnevezések
    }
}

// ---------------------------------------------------------
// Lapozó: renderPager(elem, { totalCount, page, pageSize }, oldal => betöltés(oldal))
// ---------------------------------------------------------
function renderPager(container, { totalCount, page, pageSize }, onPage) {
    const pages = Math.max(1, Math.ceil(totalCount / pageSize));
    const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
    const to = Math.min(totalCount, page * pageSize);

    const nav = document.createElement('div');
    nav.className = 'd-flex justify-content-between align-items-center mt-2';
    nav.innerHTML = `
        <small class="text-muted">${from}–${to} / ${totalCount}</small>
        <div class="btn-group btn-group-sm">
            <button type="button" class="btn btn-outline-secondary" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}>‹ Előző</button>
            <span class="btn btn-outline-secondary disabled">${page} / ${pages}</span>
            <button type="button" class="btn btn-outline-secondary" data-page="${page + 1}" ${page >= pages ? 'disabled' : ''}>Következő ›</button>
        </div>
    `;
    nav.querySelectorAll('button[data-page]').forEach(btn =>
        btn.addEventListener('click', () => onPage(parseInt(btn.dataset.page))));
    container.appendChild(nav);
}

// ---------------------------------------------------------
// Meglévő hozzárendelések címkékként, eltávolító gombbal.
// renderAssignedChips(elem, [{id, name}], 'Osztály', item => eltávolítás(item))
// ---------------------------------------------------------
function renderAssignedChips(container, items, label, onRemove) {
    container.innerHTML = '';
    if (!items || items.length === 0) {
        container.innerHTML = '<small class="text-muted">Nincs hozzárendelve.</small>';
        return;
    }
    items.forEach(item => {
        const chip = document.createElement('span');
        chip.className = 'badge rounded-pill text-bg-light border me-1 mb-1 d-inline-flex align-items-center';
        chip.style.fontSize = '0.85rem';
        chip.textContent = item.name;

        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'btn-close ms-2';
        remove.style.fontSize = '0.6rem';
        remove.title = 'Eltávolítás';
        remove.setAttribute('aria-label', `Eltávolítás: ${item.name}`);
        remove.addEventListener('click', () => {
            if (confirm(`Biztosan eltávolítod: ${label} – ${item.name}?`)) onRemove(item);
        });

        chip.appendChild(remove);
        container.appendChild(chip);
    });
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
    // Közös kijelentkezés gomb (az aloldalakon): <button class="js-logout">
    document.querySelectorAll('.js-logout').forEach(btn => btn.addEventListener('click', () => {
        if (confirm('Biztosan ki szeretnél jelentkezni? (A már mentett válaszok megmaradnak.)')) logout();
    }));
    applyTerms();
    updateNavbar();
    refreshTerms();
});

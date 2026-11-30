// API Configuration
// Az API címe a js/config.js-ből jön (fejlesztés: localhost:5293, hordozható exe: ugyanaz az origin)
const API_BASE_URL = window.EXAMSYSTEM_API_BASE || 'http://localhost:5293/api';

// A WebUI gyökere (ahol az index.html van) – almappákból (student/, teacher/) is helyes átirányításhoz
const APP_ROOT = new URL('../', document.currentScript.src).href;

function appUrl(path) {
    return APP_ROOT + path;
}

// Query string összeállítása: a null / undefined / üres értékeket kihagyja
function qs(params) {
    const search = new URLSearchParams();
    Object.entries(params).forEach(([key, value]) => {
        if (value !== null && value !== undefined && value !== '') {
            search.append(key, value);
        }
    });
    const str = search.toString();
    return str ? `?${str}` : '';
}

// Olvasható hibaüzenet a szerver válaszából (sima szöveg vagy ASP.NET ValidationProblemDetails)
function extractErrorMessage(data, status) {
    if (!data) return `HTTP ${status}`;
    if (typeof data === 'string') return data;
    if (data.errors) {
        return Object.values(data.errors).flat().join(' ');
    }
    return data.message || data.title || `HTTP ${status}`;
}

// Helper function for API calls
async function apiCall(endpoint, method = 'GET', body = null, requiresAuth = true) {
    const headers = {};
    if (body !== null) {
        headers['Content-Type'] = 'application/json';
    }

    const token = localStorage.getItem('token');
    if (requiresAuth && token) {
        headers['Authorization'] = `Bearer ${token}`;
    }

    const options = { method, headers };
    if (body !== null) {
        options.body = JSON.stringify(body);
    }

    const response = await fetch(`${API_BASE_URL}${endpoint}`, options);

    let data = null;
    const contentType = response.headers.get('content-type') || '';
    if (contentType.includes('json')) {
        data = await response.json();
    } else {
        data = await response.text();
    }

    // 401 = lejárt / érvénytelen token → kijelentkeztetés.
    // (403 = nincs jogosultság: csak hibaüzenet, nem léptetünk ki.)
    if (response.status === 401 && requiresAuth) {
        localStorage.removeItem('token');
        localStorage.removeItem('user');
        window.location.href = appUrl('index.html');
        throw new Error('A munkamenet lejárt, jelentkezz be újra.');
    }

    if (!response.ok) {
        const error = new Error(extractErrorMessage(data, response.status));
        error.status = response.status;
        throw error;
    }

    return data;
}

// Auth API calls
const authApi = {
    register: (name, email, password) =>
        apiCall('/auth/register-student', 'POST', { name, email, password }, false),

    login: (email, password) =>
        apiCall('/auth/login', 'POST', { email, password }, false)
};

// User API calls
const userApi = {
    me: () => apiCall('/user/me'),

    // filters: { q, ouId, subjectId, active }
    list: (role, page = 1, pageSize = 20, filters = {}) =>
        apiCall(`/user/list${qs({ role, page, pageSize, ...filters })}`),

    delete: (userId) => apiCall(`/user/${userId}`, 'DELETE'),

    createTeacher: (name, email, password, organizationUnitIds = [], subjectIds = []) =>
        apiCall('/user/create-teacher', 'POST', { name, email, password, organizationUnitIds, subjectIds }),

    createAdmin: (name, email, password) =>
        apiCall('/user/create-admin', 'POST', { name, email, password }),

    createStudent: (name, email, password, organizationUnitId = null, subjectIds = []) =>
        apiCall('/user/create-student', 'POST', { name, email, password, organizationUnitId, subjectIds }),

    assignOrganization: (userId, organizationUnitId) =>
        apiCall('/user/assign-organization', 'POST', { userId, organizationUnitId }),

    assignSubject: (userId, subjectId) =>
        apiCall('/user/assign-subject', 'POST', { userId, subjectId }),

    unassignOrganization: (userId, organizationUnitId) =>
        apiCall('/user/unassign-organization', 'POST', { userId, organizationUnitId }),

    unassignSubject: (userId, subjectId) =>
        apiCall('/user/unassign-subject', 'POST', { userId, subjectId }),

    changeActive: (userId, isActive) =>
        apiCall('/user/change-active', 'POST', { userId, isActive }),

    changeName: (userId, newName) =>
        apiCall('/user/change-name', 'POST', { userId, newName }),

    changeEmail: (userId, newEmail) =>
        apiCall('/user/change-email', 'POST', { userId, newEmail }),

    changePassword: (userId, newPassword, currentPassword = null) =>
        apiCall('/user/change-password', 'POST', { userId, newPassword, currentPassword }),

    changeRole: (userId, newRole) =>
        apiCall('/user/change-role', 'POST', { userId, newRole })
};

// Organization Unit API calls
const organizationApi = {
    list: () => apiCall('/organizationunit/list'),
    create: (name) => apiCall('/organizationunit/create', 'POST', { name }),
    update: (id, name) => apiCall('/organizationunit/update', 'POST', { id, name }),
    changeActive: (id, isActive) => apiCall('/organizationunit/change-active', 'POST', { id, isActive })
};

// Subject API calls
const subjectApi = {
    list: () => apiCall('/subject/list'),
    create: (name) => apiCall('/subject/create', 'POST', { name }),
    update: (id, name) => apiCall('/subject/update', 'POST', { id, name }),
    changeActive: (id, isActive) => apiCall('/subject/change-active', 'POST', { id, isActive }),
    // Tantárgy hozzárendelése felhasználóhoz
    assign: (subjectId, userId) => userApi.assignSubject(userId, subjectId)
};

// Exam API calls
const examApi = {
    // active: true / false / null (null = mindegy)
    list: (ouId, subjectId, active, page = 1, pageSize = 20, sort = 'start') =>
        apiCall(`/exam/list${qs({ ouId, subjectId, active, page, pageSize, sort })}`),

    // Diák: a számára elérhető vizsgák (saját osztály + tantárgy)
    available: () => apiCall('/exam/available'),

    get: (id) => apiCall(`/exam/${id}`),

    // durationMinutes: kitöltési időkorlát percben, vagy null (nincs)
    create: (name, subjectId, organizationUnitId, startTime, endTime, isActive, durationMinutes = null) =>
        apiCall('/exam/create', 'POST', { name, subjectId, organizationUnitId, startTime, endTime, isActive, durationMinutes }),

    update: (id, name, subjectId, organizationUnitId, startTime, endTime, isActive, durationMinutes = null) =>
        apiCall('/exam/update', 'PUT', { id, name, subjectId, organizationUnitId, startTime, endTime, isActive, durationMinutes }),

    changeActive: (id, isActive) => apiCall('/exam/change-active', 'POST', { id, isActive }),

    delete: (id) => apiCall(`/exam/${id}`, 'DELETE')
};

// Question API calls
const questionApi = {
    listByExam: (examId, page = 1, pageSize = 100) =>
        apiCall(`/question/exam/${examId}${qs({ page, pageSize })}`),

    get: (id) => apiCall(`/question/${id}`),

    create: (examId, text, questionType, options, correctAnswer, maxPoints, order) =>
        apiCall('/question/create', 'POST', { examId, text, questionType, options, correctAnswer, maxPoints, order }),

    update: (id, text, questionType, options, correctAnswer, maxPoints, order) =>
        apiCall('/question/update', 'PUT', { id, text, questionType, options, correctAnswer, maxPoints, order }),

    delete: (id) => apiCall(`/question/${id}`, 'DELETE')
};

// Exam Attempt API calls
const examAttemptApi = {
    start: (examId) => apiCall('/examattempt/start', 'POST', { examId }),

    get: (id) => apiCall(`/examattempt/${id}`),

    submitAnswer: (examAttemptId, questionId, responseText) =>
        apiCall('/examattempt/submit-answer', 'POST', { examAttemptId, questionId, responseText }),

    submit: (examAttemptId) => apiCall('/examattempt/submit', 'POST', { examAttemptId }),

    getMyAttempts: (examId, status, page = 1, pageSize = 20) =>
        apiCall(`/examattempt/my-attempts${qs({ examId, status, page, pageSize })}`),

    getExamAttempts: (examId, status, studentId, page = 1, pageSize = 20) =>
        apiCall(`/examattempt/exam/${examId}/attempts${qs({ status, studentId, page, pageSize })}`),

    gradeAnswer: (answerId, points, notes) =>
        apiCall('/examattempt/grade-answer', 'POST', { answerId, points, notes }),

    // Tanári kezelés
    missing: (examId) => apiCall(`/examattempt/exam/${examId}/missing`),
    grantMakeup: (examId, studentId, availableUntil) =>
        apiCall(`/examattempt/exam/${examId}/makeup`, 'POST', { studentId, availableUntil }),
    revokeMakeup: (examId, studentId) => apiCall(`/examattempt/exam/${examId}/makeup/${studentId}`, 'DELETE'),
    extend: (attemptId, minutes) => apiCall(`/examattempt/${attemptId}/extend`, 'POST', { minutes }),
    reopen: (attemptId, minutes) => apiCall(`/examattempt/${attemptId}/reopen`, 'POST', { minutes }),
    deleteAttempt: (attemptId) => apiCall(`/examattempt/${attemptId}`, 'DELETE'),

    // Eredmények letöltése CSV-ben (a token miatt fetch + blob, nem sima link)
    exportResults: async (examId) => {
        const response = await fetch(`${API_BASE_URL}/examattempt/exam/${examId}/export`, {
            headers: { 'Authorization': `Bearer ${localStorage.getItem('token')}` }
        });
        if (!response.ok) {
            throw new Error(extractErrorMessage(await response.text(), response.status));
        }
        const disposition = response.headers.get('content-disposition') || '';
        const utf8Name = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
        const plainName = /filename="?([^";]+)"?/i.exec(disposition);
        const fileName = utf8Name ? decodeURIComponent(utf8Name[1]) : plainName ? plainName[1] : `eredmenyek_${examId}.csv`;

        const url = URL.createObjectURL(await response.blob());
        const a = document.createElement('a');
        a.href = url;
        a.download = fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        URL.revokeObjectURL(url);
    }
};

// Rendszerbeállítások (megnevezések)
const settingsApi = {
    terminology: () => apiCall('/settings/terminology', 'GET', null, false),
    loginInfo: () => apiCall('/settings/login-info', 'GET', null, false),
    allTerminology: () => apiCall('/settings/terminology/all'),
    setEnvironment: (environment) => apiCall('/settings/environment', 'PUT', { environment }),
    setTerm: (envId, key, value) => apiCall('/settings/terminology', 'PUT', { envId, key, value }),
    setSelfRegistration: (enabled) => apiCall('/settings/self-registration', 'PUT', { enabled })
};

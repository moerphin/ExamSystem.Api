// Fejlesztői beállítás: a frontendet külön szerverről (pl. Live Server, :5500) vagy fájlként nyitod meg,
// az API a http://localhost:5293 címen fut.
//
// A hordozható ExamSystem.exe ezt a fájlt NEM ágyazza be: helyette saját /js/config.js-t szolgál ki,
// amely '/api'-ra állítja (a frontend és az API ott ugyanazon a címen fut).
window.EXAMSYSTEM_API_BASE = 'http://localhost:5293/api';

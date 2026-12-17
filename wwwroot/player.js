const audio = document.getElementById('audio');
const stationSelect = document.getElementById('station');
const trackNameEl = document.getElementById('trackName');
const listenersEl = document.getElementById('listeners');
const statusEl = document.getElementById('status');
const uptimeEl = document.getElementById('uptime');
const playBtn = document.getElementById('playBtn');
const pauseBtn = document.getElementById('pauseBtn');

let currentStation = 'rock';
let playStartedAt = null;   // для счётчика времени прослушивания

// --------------------------- переключение станции ---------------------------
function tune(stationId) {
    currentStation = stationId;
    // ?t=... обходит кэш браузера — сервер всегда отдаёт свежий поток
    audio.src = '/stream/' + stationId + '?t=' + Date.now();
    audio.load();
    audio.play().catch(err => {
        statusEl.textContent = 'Автовоспроизведение заблокировано — нажмите Play';
    });
    playStartedAt = Date.now();
    statusEl.textContent = '';
    refreshInfo();   // мгновенно обновить информацию о станции
}

stationSelect.addEventListener('change', e => tune(e.target.value));

playBtn.addEventListener('click', () => audio.play());
pauseBtn.addEventListener('click', () => audio.pause());

audio.addEventListener('playing', () => {
    playStartedAt = Date.now();
    statusEl.textContent = '';
});

audio.addEventListener('error', () => {
    statusEl.textContent = 'Ошибка потока. Станция может быть недоступна.';
});

// --------------------------- загрузка списка станций ---------------------------
async function loadStations() {
    try {
        const res = await fetch('/stations');
        const stations = await res.json();

        stationSelect.innerHTML = '';
        for (const s of stations) {
            const opt = document.createElement('option');
            opt.value = s.id;
            opt.textContent = `${s.name} (${s.listeners} слш.)`;
            stationSelect.appendChild(opt);
        }
        if (stations.length > 0 && !stations.some(s => s.id === currentStation)) {
            tune(stations[0].id);
        }
    } catch {
        statusEl.textContent = 'Сервер недоступен';
    }
}

// --------------------------- обновление информации каждые 5 секунд ---------------------------
async function refreshInfo() {
    try {
        const res = await fetch('/stations');
        const stations = await res.json();
        const st = stations.find(s => s.id === currentStation);
        if (st) {
            trackNameEl.textContent = '🎵 ' + st.currentTrack;
            listenersEl.textContent = 'Слушателей: ' + st.listeners;
        }
    } catch { /* сервер недоступен — пропускаем */ }
}

setInterval(refreshInfo, 5000);

// --------------------------- счётчик прослушанного времени ---------------------------
setInterval(() => {
    if (!playStartedAt || audio.paused) { uptimeEl.textContent = ''; return; }
    const sec = Math.floor((Date.now() - playStartedAt) / 1000);
    const h = String(Math.floor(sec / 3600)).padStart(2, '0');
    const m = String(Math.floor((sec % 3600) / 60)).padStart(2, '0');
    const s = String(sec % 60).padStart(2, '0');
    uptimeEl.textContent = `В эфире: ${h}:${m}:${s}`;
}, 1000);

// --------------------------- старт ---------------------------
loadStations().then(() => tune(currentStation));
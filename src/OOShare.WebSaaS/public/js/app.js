// --- UI ROUTER ---
const UI = {
    showAuth: () => {
        document.getElementById('authScreen').classList.add('active');
        document.getElementById('gridScreen').classList.remove('active');
        document.getElementById('immersiveScreen').classList.remove('active');
    },
    showGrid: () => {
        document.getElementById('authScreen').classList.remove('active');
        document.getElementById('gridScreen').classList.add('active');
        document.getElementById('immersiveScreen').classList.remove('active');
        if (document.fullscreenElement) {
            document.exitFullscreen().catch(()=>{});
        }
    },
    showImmersive: () => {
        document.getElementById('authScreen').classList.remove('active');
        document.getElementById('gridScreen').classList.remove('active');
        document.getElementById('immersiveScreen').classList.add('active');
        
        try {
            const screenEl = document.getElementById('immersiveScreen');
            if(screenEl.requestFullscreen) screenEl.requestFullscreen();
            history.pushState({ immersive: true }, "");
        } catch(e) {}
    }
};

// --- CORE APP LOGIC ---
let ws;
let instances = new Map();
let currentInstanceId = null;

const immersiveCanvas = document.getElementById('immersiveCanvas');
const ctx = immersiveCanvas.getContext('2d');

async function login() {
    const userEl = document.getElementById('username');
    const passEl = document.getElementById('password');
    const loginBtn = document.querySelector('.auth-box button');

    try {
        loginBtn.innerHTML = 'Đang kiểm tra...';
        loginBtn.disabled = true;

        const res = await fetch('/api/auth/login', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ username: userEl.value, password: passEl.value })
        });

        const data = await res.json();
        if (!res.ok) throw new Error(data.message || 'Lỗi đăng nhập');

        localStorage.setItem('token', data.token);
        localStorage.setItem('username', data.username);
        
        connect(data.token);
    } catch (e) {
        alert(e.message);
        loginBtn.innerHTML = 'Đăng nhập';
        loginBtn.disabled = false;
    }
}

function logout() {
    localStorage.removeItem('token');
    location.reload(); 
}

function connect(token) {
    const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    // Gửi token qua query param để Server WSS check
    ws = new WebSocket(`${protocol}//${window.location.host}?token=${token}`);
    
    ws.onopen = () => {
        console.log('🔓 Đăng nhập SQL thành công!');
        ws.send(JSON.stringify({ type: 'auth' }));
        UI.showGrid();
    };

    ws.onmessage = async (e) => {
        // Xử lý Frame (Blob binary) - Relay qua
        if (e.data instanceof Blob) {
            handleFrame(e.data);
            return;
        }

        // Xử lý Text JSON
        try {
            const msg = JSON.parse(e.data);
            if (msg.type === 'list') {
                renderGrid(msg.devices);
            }
        } catch(e) {}
    };

    ws.onerror = (err) => {
        console.error('Lỗi Websocket:', err);
        alert('Không kết nối được Server!');
    };

    ws.onclose = () => {
        UI.showAuth();
    };
}

async function handleFrame(blob) {
    // 32-bytes đầu là InstanceId
    const idBlob = blob.slice(0, 32);
    const imgBlob = blob.slice(32);
    
    let id = await idBlob.text();
    id = id.trim(); // Loại bỏ khoảng trắng thừa (padRight)

    // --- TÍNH TOÁN FPS ---
    if (!window.fpsStats) window.fpsStats = new Map();
    let now = performance.now();
    let stats = window.fpsStats.get(id) || { count: 0, lastTime: now, fps: 0 };
    stats.count++;
    
    if (now - stats.lastTime >= 1000) {
        stats.fps = Math.round((stats.count * 1000) / (now - stats.lastTime));
        stats.count = 0;
        stats.lastTime = now;
        
        // 1. Cập nhật Badge nhỏ ở Grid
        const badge = document.getElementById(`fps_${id}`);
        if (badge) badge.innerText = `${stats.fps} FPS`;

        // 2. Cập nhật Badge to khi đang xem Zoom (Nếu đúng máy này)
        if (currentInstanceId === id) {
            const immBadge = document.getElementById('immersiveFps');
            if (immBadge) immBadge.innerText = `${stats.fps} FPS`;
        }
    }
    window.fpsStats.set(id, stats);

    const url = URL.createObjectURL(imgBlob);
    const img = new Image();
    
    img.onload = () => {
        // 1. Phóng lên màn hình Immersive (Nếu đang xem máy này)
        if (currentInstanceId === id && document.getElementById('immersiveScreen').classList.contains('active')) {
            if (immersiveCanvas.width !== img.width) immersiveCanvas.width = img.width;
            if (immersiveCanvas.height !== img.height) immersiveCanvas.height = img.height;
            ctx.drawImage(img, 0, 0);
        }

        // 2. Cập nhật Thumbnail ngoài Grid
        const thumbCanvas = document.getElementById(`thumb_${id}`);
        if (thumbCanvas) {
            if (thumbCanvas.width !== img.width) thumbCanvas.width = img.width;
            if (thumbCanvas.height !== img.height) thumbCanvas.height = img.height;
            const ctxThumb = thumbCanvas.getContext('2d');
            ctxThumb.drawImage(img, 0, 0);
        }

        URL.revokeObjectURL(url);
    };
    img.src = url;
}

function renderGrid(deviceList) {
    const grid = document.getElementById('deviceList');
    grid.innerHTML = '';
    
    deviceList.forEach(dev => {
        const globalId = `${dev.hostPcName}_${dev.ldIndex}`;
        const div = document.createElement('div');
        div.className = 'device-card';
        div.onclick = () => openImmersive(globalId);
        
        div.innerHTML = `
            <span class="fps-badge" id="fps_${globalId}">0 FPS</span>
            <canvas id="thumb_${globalId}"></canvas>
            <div class="device-info">Máy ${dev.ldIndex} (Online)</div>
        `;
        grid.appendChild(div);
    });
}

function openImmersive(id) {
    currentInstanceId = id;
    UI.showImmersive();
    if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify({ type: 'select', instanceId: id }));
    }
}

function closeImmersive() {
    UI.showGrid();
    if (ws && ws.readyState === WebSocket.OPEN) {
        let hName = "";
        if (currentInstanceId && currentInstanceId.includes('_')) {
            hName = currentInstanceId.split('_')[0];
        }
        ws.send(JSON.stringify({ type: 'select', instanceId: "", hostPcName: hName })); 
    }
    currentInstanceId = null;
}

// Escaping
window.addEventListener('popstate', () => closeImmersive());
document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && document.getElementById('immersiveScreen').classList.contains('active')) {
        closeImmersive();
    }
});

// --- INPUT LOGIC --- 
let isDown = false;
function sendInput(action, x, y) {
    if (!currentInstanceId || !ws || ws.readyState !== WebSocket.OPEN) return;
    
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x > immersiveCanvas.width) x = immersiveCanvas.width;
    if (y > immersiveCanvas.height) y = immersiveCanvas.height;

    ws.send(JSON.stringify({
        type: 'input',
        instanceId: currentInstanceId,
        action: action,
        x: Math.round(x),
        y: Math.round(y)
    }));
}

function handlePointer(type, e) {
    e.preventDefault(); // Tránh scroll bậy
    const isTouch = e.type.startsWith('touch');
    const pointer = isTouch ? (e.touches.length > 0 ? e.touches[0] : e.changedTouches[0]) : e;
    
    let x, y;
    const isPortraitRotated = window.innerWidth <= 768 && window.innerHeight > window.innerWidth;

    if (isPortraitRotated) {
        // Tọa độ đã bị CSS quay 90 độ
        const W = window.innerWidth;
        const H = window.innerHeight;
        
        x = pointer.clientY * (immersiveCanvas.width / H);
        y = (W - pointer.clientX) * (immersiveCanvas.height / W);
    } else {
        const rect = immersiveCanvas.getBoundingClientRect();
        const scaleX = immersiveCanvas.width / rect.width;
        const scaleY = immersiveCanvas.height / rect.height;
        x = (pointer.clientX - rect.left) * scaleX;
        y = (pointer.clientY - rect.top) * scaleY;
    }

    sendInput(type, x, y);
}

// Bắt Touch / Mouse k dính UI
['touchstart', 'mousedown'].forEach(evt => immersiveCanvas.addEventListener(evt, e => {
    isDown = true;
    handlePointer('mousedown', e);
}, {passive: false}));

['touchmove', 'mousemove'].forEach(evt => immersiveCanvas.addEventListener(evt, e => {
    if (!isDown) return;
    handlePointer('mousemove', e);
}, {passive: false}));

['touchend', 'mouseup'].forEach(evt => immersiveCanvas.addEventListener(evt, e => {
    isDown = false;
    handlePointer('mouseup', e);
}));

function changeLayout(cols) {
    const grid = document.getElementById('deviceList');
    grid.className = `device-grid cols-${cols}`;
}

// Chạm vào Canvas Immersive để thoát (Nếu là mobile k có nút)
immersiveCanvas.onclick = (e) => {
    // Nếu click 2 lần nhanh hoặc nhấn giữ? 
    // Tạm thời chưa làm nút thoát để user hưởng thụ full màn
};

// ... các logic input giữ nguyên toán tử quay 90 độ ...

// Setup Init
window.onload = () => {
    const savedToken = localStorage.getItem('token');
    if (savedToken) {
        connect(savedToken);
    } else {
        UI.showAuth();
    }
};

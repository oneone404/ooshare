import express from 'express';
import http from 'http';
import path from 'path';
import cors from 'cors';
import jwt from 'jsonwebtoken';
import bcrypt from 'bcryptjs';
import { PrismaClient } from '@prisma/client';
import { WebSocketServer } from 'ws';

const app = express();
const server = http.createServer(app);
const prisma = new PrismaClient();
const JWT_SECRET = process.env.JWT_SECRET || 'ooshare-super-secret-key';

// Map luu tru cac Host PC dang online
const hostClients = new Map<string, any>();
// Map theo dõi trạng thái focus của từng Client (WebSocket -> instanceId | null (Grid))
const clientFocusMap = new Map<any, string | null>();

// Cấu hình WebSocket MỘT mối duy nhất (hủy bỏ relayServer cũ gây xung đột)
const wss = new WebSocketServer({ server });

// Middleware
app.use(cors());
app.use(express.json());

// Server Static Files (Dashboard UI)
const publicPath = path.join(__dirname, '..', 'public');
app.use(express.static(publicPath));

// --- API AUTH (LOGIN VỚI SQL) ---
app.post('/api/auth/login', async (req, res) => {
    try {
        const { username, password } = req.body;
        console.log(`🔑 Thử đăng nhập: ${username}`);
        const user = await prisma.user.findUnique({ where: { username } });
        
        if (!user || !(await bcrypt.compare(password, user.password))) {
            console.warn(`❌ Đăng nhập thất bại: ${username}`);
            return res.status(401).json({ message: 'Sai tài khoản hoặc mật khẩu!' });
        }
        
        const token = jwt.sign({ userId: user.id, username: user.username }, JWT_SECRET, { expiresIn: '7d' });
        console.log(`✅ Đăng nhập thành công: ${username}`);
        res.json({ token, username: user.username });
    } catch (e) {
        res.status(500).json({ error: 'Lỗi server SQL' });
    }
});

// --- XỬ LÝ WEBSOCKET (DASHBOARD + HOST PC) ---
wss.on('connection', (ws: any, req: any) => {
    const url = new URL(req.url || '', `http://${req.headers.host}`);
    
    // LẤY TOKEN TỪ URL (Dashboard) HOẶC HEADER (Host PC)
    let token = url.searchParams.get('token');
    if (!token && req.headers['authorization']) {
        token = req.headers['authorization'].replace('Bearer ', '');
    }
    
    let currentUser = null;
    if (token) {
        try { 
            currentUser = jwt.verify(token, JWT_SECRET); 
            console.log(`🔓 Thiết bị [${(currentUser as any).username}] đã bắt tay thành công!`);
        } catch(e) {
            console.warn('❌ Token không hợp lệ.');
            ws.close(); return;
        }
    } else {
        console.warn('⚠️ Kết nối không có định danh bị từ chối.');
        ws.close(); return;
    }

    // --- HÀM SYNC FPS THÔNG MINH CHO TỪNG HOST ---
    const broadcastFpsSync = async (targetHost: string) => {
        const hostWs = hostClients.get(targetHost);
        if (!hostWs) return;

        // 1. Phân loại yêu cầu từ toàn bộ Clients (Dashboard)
        const activeFocusIds = new Set<string>();
        let globalGridMode = false;

        wss.clients.forEach((client: any) => {
            if (client.readyState === 1 && clientFocusMap.has(client)) {
                const focusId = clientFocusMap.get(client);
                if (focusId) {
                    activeFocusIds.add(focusId);
                } else {
                    globalGridMode = true;
                }
            }
        });

        // 2. Lấy danh sách máy thực tế từ DB để gán FPS cụ thể
        const dbDevices = await prisma.device.findMany({ where: { hostPcName: targetHost } });
        const fpsMap: Record<string, number> = {};

        dbDevices.forEach(dev => {
            const gid = `${targetHost}_${dev.ldIndex}`;
            if (activeFocusIds.has(gid)) {
                fpsMap[gid] = 60;
            } else if (globalGridMode) {
                fpsMap[gid] = 5;
            } else {
                fpsMap[gid] = 0;
            }
        });

        console.log(`📡 [SYNC] Gửi bảng FPS cho ${targetHost}:`, fpsMap);

        // 3. Gửi lệnh đồng bộ xuống Host
        hostWs.send(JSON.stringify({
            type: 'sync_fps',
            fpsMap: fpsMap
        }));
    };

    ws.on('message', async (data: any, isBinary: boolean) => {
        // --- XỬ LÝ KHUNG HÌNH (BINARY STREAM) ---
        if (isBinary) {
            wss.clients.forEach(client => {
                if (client !== ws && client.readyState === 1) {
                    client.send(data, { binary: true });
                }
            });
            return;
        }

        try {
            const msg = JSON.parse(data.toString());
            
            // 1. HOST PC BÁO DANH SÁCH MÁY LÊN
            if (msg.type === 'host_info') {
                const hostName = msg.hostPcName || 'HostPC-Local';
                hostClients.set(hostName, ws);
                
                if (msg.devices) {
                    for (const dev of msg.devices) {
                        try {
                            await prisma.device.upsert({
                                where: { hostPcName_ldIndex: { hostPcName: hostName, ldIndex: dev.ldIndex } },
                                update: { isOnline: true },
                                create: { 
                                    hostPcName: hostName, 
                                    ldIndex: dev.ldIndex, 
                                    displayName: `LD-${dev.ldIndex}`,
                                    isOnline: true 
                                }
                            });
                        } catch (upsertErr) {
                            console.error(`❌ Lỗi SQL Upsert cho máy ${dev.ldIndex}:`, upsertErr);
                        }
                    }
                    console.log(`✅ Host [${hostName}] đã nộp ${msg.devices.length} máy lên SQL.`);

                    // BROADCAST TỨC KHẮC LÊN MÀN HÌNH DASHBOARD ĐỂ HIỆN LƯỚI
                    const dbDevices = await prisma.device.findMany({ where: { isOnline: true } });
                    const listStr = JSON.stringify({ type: 'list', devices: dbDevices });
                    wss.clients.forEach(client => {
                        if (client !== ws && client.readyState === 1) {
                            client.send(listStr);
                        }
                    });
                }
            }

            // 2. DASHBOARD ĐĂNG NHẬP (LẤY DANH SÁCH MÁY)
            if (msg.type === 'auth') {
                clientFocusMap.set(ws, null); // Mặc định vào là ở Grid
                const dbDevices = await prisma.device.findMany({ where: { isOnline: true } });
                ws.send(JSON.stringify({ type: 'list', devices: dbDevices }));
                // Sync FPS cho mọi Host vì Client này vừa xuất hiện ở Grid
                hostClients.forEach((_, name) => broadcastFpsSync(name));
            }
            
            // 3. ĐIỀU KHIỂN & CHỌN MÁY (ROUTING TO HOST)
            if (msg.type === 'input' || msg.type === 'select') {
                let hostName = msg.hostPcName;
                if (!hostName && msg.instanceId && msg.instanceId.includes('_')) {
                    hostName = msg.instanceId.split('_')[0];
                }

                // Cập nhật trạng thái Focus của Client Dashboard
                if (msg.type === 'select') {
                    clientFocusMap.set(ws, msg.instanceId || null);
                    // Nếu có host cụ thể thì sync host đó, nếu không có (thoát bậy) thì sync mọi host
                    if (hostName) {
                        broadcastFpsSync(hostName);
                    } else {
                        hostClients.forEach((_, name) => broadcastFpsSync(name));
                    }
                }

                if (hostName) {
                    const host = hostClients.get(hostName);
                    if (host) host.send(data.toString());
                }
            }
        } catch(e) {
            console.error('❌ Lỗi xử lý JSON Command từ Client:', e);
        }
    });

    ws.on('close', () => {
        // Nếu là Dashboard, xóa focus và sync lại FPS cho các Host liên quan
        if (clientFocusMap.has(ws)) {
            clientFocusMap.delete(ws);
            // Sync lại cho mọi host (Đơn giản nhất)
            hostClients.forEach((_, name) => broadcastFpsSync(name));
        }
        // Nếu là Host, xóa khỏi Map
        hostClients.forEach((v, k) => { if(v === ws) hostClients.delete(k); });
    });
});

// --- SERVER KHỞI CHẠY ---
const PORT = process.env.PORT || 4000;
server.listen(PORT, () => {
    console.log(`🚀 OOShare SaaS Online: http://localhost:${PORT}`);
});

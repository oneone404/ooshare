import { Server } from 'http';
import { WebSocketServer, WebSocket } from 'ws';
import jwt from 'jsonwebtoken';

const JWT_SECRET = process.env.JWT_SECRET || 'fallback_secret';

// Quản lý Sockets theo Phòng (UserId)
// Cấu trúc: Map<UserId, { hosts: Set<WebSocket>, clients: Set<WebSocket> }>
const rooms = new Map<string, { hosts: Set<WebSocket>, clients: Set<WebSocket> }>();

function getRoom(userId: string) {
  if (!rooms.has(userId)) {
    rooms.set(userId, { hosts: new Set(), clients: new Set() });
  }
  return rooms.get(userId)!;
}

export const setupWebSocket = (server: Server) => {
  const wss = new WebSocketServer({ server });

  wss.on('connection', (ws: WebSocket, req: any) => {
    // 1. Phân giải danh tính từ Token
    const urlParams = new URLSearchParams(req.url.split('?')[1]);
    const role = req.headers['role'] || urlParams.get('role');
    const authHeader = req.headers['authorization'];
    const token = authHeader?.startsWith('Bearer ') ? authHeader.substring(7) : urlParams.get('token');

    let userId: string | null = null;
    
    if (token) {
      try {
        const decoded: any = jwt.verify(token, JWT_SECRET);
        userId = decoded.id; // Lấy ID người dùng từ Token
      } catch (err) {
        console.error('❌ [AUTH] Token WebSocket không hợp lệ:', err.message);
        ws.close(4001, 'Invalid Token');
        return;
      }
    }

    if (!userId) {
      console.warn('⚠️ [AUTH] Kết nối không có định danh bị từ chối.');
      ws.close(4002, 'Auth Required');
      return;
    }

    const room = getRoom(userId);

    if (role === 'HostPC') {
      console.log(`🖥️ [RELAY] [User:${userId}] HostPC đã thả neo.`);
      room.hosts.add(ws);

      ws.on('message', (message, isBinary) => {
        // Chỉ ném cho Client TRONG CÙNG PHÒNG của User đó
        room.clients.forEach(client => {
          if (client.readyState === WebSocket.OPEN) {
            client.send(message, { binary: isBinary });
          }
        });
      });

      ws.on('close', () => {
        console.log(`❌ [RELAY] [User:${userId}] HostPC đã ngắt kết nối.`);
        room.hosts.delete(ws);
      });

    } else {
      console.log(`🌐 [RELAY] [User:${userId}] Web Client đã vào Dashboard.`);
      room.clients.add(ws);

      ws.on('message', (message, isBinary) => {
        // Chỉ ném cho Host TRONG CÙNG PHÒNG của User đó
        room.hosts.forEach(host => {
          if (host.readyState === WebSocket.OPEN) {
            host.send(message, { binary: isBinary });
          }
        });
      });

      ws.on('close', () => {
        console.log(`❌ [RELAY] [User:${userId}] Web Client đã thoát.`);
        room.clients.delete(ws);
      });
    }
  });

  return wss;
};

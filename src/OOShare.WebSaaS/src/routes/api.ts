import { Router } from 'express';
import { login, register } from '../controllers/authController';
import { getMyDevices } from '../controllers/deviceController';
import { authMiddleware } from '../middlewares/authMiddleware';

const router = Router();

// Các chướng ngại vật Auth
router.post('/register', register);
// Khung Đăng Nhập
router.post('/login', login);

// Lấy danh sách máy ảo (Sẽ bị chặn nếu Mất Thẻ)
router.get('/devices', authMiddleware, getMyDevices);

export default router;

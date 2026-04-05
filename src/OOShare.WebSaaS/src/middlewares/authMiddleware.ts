import jwt from 'jsonwebtoken';

const JWT_SECRET = process.env.JWT_SECRET || 'fallback_secret';

export const authMiddleware = (req: any, res: any, next: any) => {
  const token = req.headers.authorization?.split(' ')[1];
  
  if (!token) {
    return res.status(401).json({ error: 'Truy cập bị từ chối! Yêu cầu Thẻ Token.' });
  }

  try {
    const decoded = jwt.verify(token, JWT_SECRET);
    req.user = decoded; // Dịch ngược thẻ Token thành thông tin User
    next(); // Cho phép đi tiếp vào các trạm API
  } catch (ex) {
    res.status(401).json({ error: 'Token đã hết hạn hoặc bị giả mạo!' });
  }
};

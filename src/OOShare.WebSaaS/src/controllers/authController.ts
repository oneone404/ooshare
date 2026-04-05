import bcrypt from 'bcryptjs';
import jwt from 'jsonwebtoken';
import prisma from '../config/db';

const JWT_SECRET = process.env.JWT_SECRET || 'fallback_secret';

export const register = async (req: any, res: any) => {
  try {
    const { username, password } = req.body;
    
    // Kiểm tra trùng lặp
    const existing = await prisma.user.findUnique({ where: { username } });
    if (existing) return res.status(400).json({ error: 'Username đã có người sở hữu!' });

    // Cấp phát tài khoản
    const hashedPassword = await bcrypt.hash(password, 10);
    const user = await prisma.user.create({
      data: { username, password: hashedPassword }
    });
    
    res.json({ success: true, userId: user.id });
  } catch (err: any) {
    res.status(500).json({ error: err.message });
  }
};

export const login = async (req: any, res: any) => {
  try {
    const { username, password } = req.body;
    
    const user = await prisma.user.findUnique({ where: { username } });
    if (!user) return res.status(401).json({ error: 'Sai tài khoản' });

    const valid = await bcrypt.compare(password, user.password);
    if (!valid) return res.status(401).json({ error: 'Sai mật khẩu' });

    // Thành công -> Bơm Token
    const token = jwt.sign(
      { id: user.id, username: user.username, role: user.role }, 
      JWT_SECRET, 
      { expiresIn: '30d' } // Token sống 1 tháng
    );
    
    res.json({ token, username: user.username, role: user.role });
  } catch (err: any) {
    res.status(500).json({ error: err.message });
  }
};

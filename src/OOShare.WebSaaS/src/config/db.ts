import { PrismaClient } from '@prisma/client';

// Đảm bảo chỉ có 1 kết nối duy nhất tồn tại để tránh sập Database (Singleton Pattern)
const prisma = new PrismaClient();

export default prisma;

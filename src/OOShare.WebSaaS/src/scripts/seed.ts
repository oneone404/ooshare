import { PrismaClient } from '@prisma/client';
const prisma = new PrismaClient();

async function run() {
  const admin = await prisma.user.findUnique({where: {username:'admin'}});
  if(!admin) return console.log('❌ Chưa tạo user admin. Khách hãy đăng ký trước!');
  
  for(let i=1; i<=15; i++) {
    await prisma.device.upsert({
      where: { id: 'ld-'+i },
      update: { userId: admin.id, displayName: 'LDPlayer Mây #'+i, hostPcName: 'SERVER-VN-1' },
      create: { id: 'ld-'+i, ldIndex: i, displayName: 'LDPlayer Mây #'+i, hostPcName: 'SERVER-VN-1', userId: admin.id }
    });
  }
  console.log('✅ Đã Cấp Phát thành công 15 thiết bị ảo hóa cho tài khoản admin!');
}
run();

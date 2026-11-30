import { useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { authService } from '../services/authService';
import { useUser } from '../context/UserContext';
import { useToastNotifications } from './useToastNotifications';
import { portalMode } from '../config/portal';
import type {
    LoginRequestDto,
    RegisterRequestDto,
    ForgotPasswordRequestDto,
    ResetPasswordRequestDto
} from '../types/user';

export const useAuthAction = () => {
    const [isLoading, setIsLoading] = useState<boolean>(false);
    const { loginSuccess, logoutClient } = useUser();
    const { toasts, notify, dismissToast } = useToastNotifications();
    const navigate = useNavigate();
    const location = useLocation();

    const handleLogin = async (payload: LoginRequestDto): Promise<{ success: boolean; message?: string }> => {
        setIsLoading(true);
        try {
            const res = await authService.login(payload);
            const authData = res.data;

            if (res.success && authData) {
                const isStaffRole = ['Admin', 'Staff', 'Shipper'].includes(authData.role);

                // Block wrong role only on single-purpose Vercel domains (ignored locally when portalMode === 'all')
                if (portalMode === 'admin' && !isStaffRole) {
                    logoutClient();
                    notify('Tài khoản khách hàng không có quyền truy cập cổng quản trị.', 'error');
                    return { success: false, message: 'Tài khoản khách hàng không có quyền truy cập cổng quản trị.' };
                }
                if (portalMode === 'member' && isStaffRole) {
                    logoutClient();
                    notify('Vui lòng đăng nhập tài khoản quản trị tại trang quản lý.', 'error');
                    return { success: false, message: 'Vui lòng đăng nhập tài khoản quản trị tại trang quản lý.' };
                }

                loginSuccess(authData);
                notify('Đăng nhập thành công!', 'success');
                setTimeout(() => {
                    if (authData.role === 'Admin') {
                        navigate('/admin/settings');
                    } else if (authData.role === 'Staff') {
                        navigate('/staff/books');
                    } else if (authData.role === 'Shipper') {
                        navigate('/shipper/orders');
                    } else {
                        const from = location.state?.from;
                        const pathname = typeof from?.pathname === 'string' ? from.pathname : '/';
                        const allowed = pathname === '/' || /^\/books\/\d+$/.test(pathname);
                        navigate(allowed ? pathname + (typeof from?.search === 'string' ? from.search : '') : '/');
                    }
                }, 400);
                return { success: true };
            } else {
                const msg = res.message || 'Đăng nhập thất bại.';
                notify(msg, 'error');
                return { success: false, message: msg };
            }
        } catch (err: any) {
            const msg = err.message || 'Lỗi kết nối máy chủ.';
            notify(msg, 'error');
            return { success: false, message: msg };
        } finally {
            setIsLoading(false);
        }
    };

    const handleRegister = async (payload: RegisterRequestDto): Promise<{ success: boolean; message?: string }> => {
        setIsLoading(true);
        try {
            const res = await authService.register(payload);
            if (res.success) {
                notify('Đăng ký tài khoản thành công! Vui lòng đăng nhập.', 'success');
                setTimeout(() => navigate('/login'), 700);
                return { success: true };
            } else {
                notify(res.message || 'Đăng ký thất bại.', 'error');
                return { success: false, message: res.message || 'Đăng ký thất bại.' };
            }
        } catch (err: any) {
            const msg = err.message || 'Lỗi kết nối máy chủ.';
            notify(msg, 'error');
            return { success: false, message: msg };
        } finally {
            setIsLoading(false);
        }
    };

    const handleLogout = async () => {
        setIsLoading(true);
        try {
            await authService.logout();
        } catch {
            // Dù API logout lỗi mạng vẫn xóa phiên ở client (E1)
        } finally {
            logoutClient();
            notify('Đăng xuất thành công!', 'success');
            navigate('/', { replace: true });
            setIsLoading(false);
        }
    };

    const handleForgotPassword = async (payload: ForgotPasswordRequestDto): Promise<boolean> => {
        setIsLoading(true);
        try {
            const res = await authService.forgotPassword(payload);
            if (res.success) {
                notify(res.message || 'Liên kết đặt lại mật khẩu đã được gửi về email của bạn. Vui lòng kiểm tra hộp thư!', 'success');
                return true;
            } else {
                notify(res.message || 'Không thể gửi yêu cầu đặt lại mật khẩu.', 'error');
                return false;
            }
        } catch (err: any) {
            notify(err.message || 'Lỗi kết nối máy chủ.', 'error');
            return false;
        } finally {
            setIsLoading(false);
        }
    };

    const handleResetPassword = async (payload: ResetPasswordRequestDto) => {
        setIsLoading(true);
        try {
            const res = await authService.resetPassword(payload);
            if (res.success) {
                notify(res.message || 'Đổi mật khẩu thành công! Vui lòng đăng nhập lại.', 'success');
                setTimeout(() => navigate('/login'), 1200);
            } else {
                notify(res.message || 'Đặt lại mật khẩu thất bại.', 'error');
            }
        } catch (err: any) {
            notify(err.message || 'Lỗi kết nối máy chủ.', 'error');
        } finally {
            setIsLoading(false);
        }
    };

    return {
        isLoading,
        toasts,
        notify,
        dismissToast,
        handleLogin,
        handleRegister,
        handleLogout,
        handleForgotPassword,
        handleResetPassword
    };
};
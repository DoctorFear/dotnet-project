import React from 'react';
import { Navigate, Outlet, useNavigate } from 'react-router-dom';
import { ShieldAlert, ArrowLeft } from 'lucide-react';
import { useUser } from '../../context/UserContext';
import type { UserRole } from '../../types/user';

interface ProtectedRouteProps {
    allowedRoles?: UserRole[];
}

const getDefaultHomeByRole = (role?: UserRole): string => {
    switch (role) {
        case 'Admin':
            return '/admin/reports';
        case 'Staff':
            return '/staff/books';
        case 'Shipper':
            return '/shipper/orders';
        default:
            return '/';
    }
};

export const ProtectedRoute: React.FC<ProtectedRouteProps> = ({ allowedRoles }) => {
    const { isLoggedIn, user } = useUser();
    const navigate = useNavigate();

    // 1. Chưa đăng nhập -> Chuyển hướng về trang Login
    if (!isLoggedIn) {
        return <Navigate to="/login" replace />;
    }

    // 2. Đã đăng nhập nhưng không đủ quyền truy cập -> Hiển thị thông báo 403
    if (allowedRoles && user && !allowedRoles.includes(user.role)) {
        const fallbackPath = getDefaultHomeByRole(user.role);
        return (
            <div
                style={{
                    minHeight: '100vh',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    padding: '24px',
                    background: '#f8fafc',
                    fontFamily: 'inherit',
                }}
            >
                <div
                    role="alert"
                    style={{
                        maxWidth: '460px',
                        width: '100%',
                        background: '#ffffff',
                        borderRadius: '16px',
                        padding: '32px 28px',
                        textAlign: 'center',
                        boxShadow: '0 10px 30px rgba(15, 23, 42, 0.08)',
                        border: '1px solid #e2e8f0',
                    }}
                >
                    <div
                        style={{
                            width: '56px',
                            height: '56px',
                            margin: '0 auto 16px',
                            borderRadius: '50%',
                            background: '#fef2f2',
                            color: '#dc2626',
                            display: 'flex',
                            alignItems: 'center',
                            justifyContent: 'center',
                        }}
                    >
                        <ShieldAlert size={28} />
                    </div>
                    <h1 style={{ fontSize: '20px', fontWeight: 700, color: '#0f172a', margin: '0 0 8px' }}>
                        Không có quyền truy cập (403)
                    </h1>
                    <p style={{ fontSize: '14px', color: '#475569', lineHeight: 1.6, margin: '0 0 24px' }}>
                        Tài khoản hiện tại của bạn đang có vai trò <strong>{user.role}</strong>, không được phép
                        truy cập vào trang này.
                    </p>
                    <button
                        type="button"
                        onClick={() => navigate(fallbackPath, { replace: true })}
                        style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: '8px',
                            padding: '10px 20px',
                            borderRadius: '10px',
                            border: 'none',
                            background: '#0f172a',
                            color: '#ffffff',
                            fontSize: '14px',
                            fontWeight: 600,
                            cursor: 'pointer',
                        }}
                    >
                        <ArrowLeft size={16} />
                        Quay về trang chính của {user.role}
                    </button>
                </div>
            </div>
        );
    }

    // 3. Hợp lệ -> Render tiếp nội dung của Route con
    return <Outlet />;
};

export default ProtectedRoute;
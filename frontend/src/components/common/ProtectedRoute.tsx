import React from 'react';
import { Navigate, Outlet, useNavigate } from 'react-router-dom';
import { ShieldAlert, Lock } from 'lucide-react';
import { useUser } from '../../context/UserContext';
import type { UserRole } from '../../types/user';
import TopBar from '../layout/TopBar';
import Header from '../layout/Header';
import Navbar from '../layout/Navbar';
import AdminLayout from '../layout/admin/AdminLayout';
import AccessBlockedCard from './AccessBlockedCard';
import styles from './ProtectedRoute.module.css';

interface ProtectedRouteProps {
    allowedRoles?: UserRole[];
    allowGuest?: boolean;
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

export const ProtectedRoute: React.FC<ProtectedRouteProps> = ({ allowedRoles, allowGuest = false }) => {
    const { isLoggedIn, user } = useUser();
    const navigate = useNavigate();

    // 1. Chưa đăng nhập -> Cho phép nếu route hỗ trợ Guest, ngược lại chuyển về Login
    if (!isLoggedIn) {
        if (allowGuest) {
            return <Outlet />;
        }
        return <Navigate to="/login" replace />;
    }

    // 2. Đã đăng nhập nhưng không đủ quyền truy cập -> Hiển thị thông báo 403 đồng nhất theo vai trò
    if (allowedRoles && user && !allowedRoles.includes(user.role)) {
        const fallbackPath = getDefaultHomeByRole(user.role);

        if (user.role === 'Admin' || user.role === 'Staff') {
            return (
                <AdminLayout
                    title="Phân quyền truy cập"
                    subtitle="Khu vực quản trị & vận hành hệ thống AncientBook"
                    badge="HTTP 403"
                >
                    <div className={styles.portalStage}>
                        <AccessBlockedCard
                            icon={<ShieldAlert size={24} />}
                            badgeText="Không có quyền truy cập (403)"
                            title="Trang này không thuộc phạm vi vai trò của bạn"
                            message={
                                <>
                                    Tài khoản hiện tại của bạn đang có vai trò <strong>{user.role}</strong>, không được
                                    phép truy cập vào phân hệ chức năng này.
                                </>
                            }
                            primaryAction={{
                                label: `Quay về trang chính của ${user.role}`,
                                onClick: () => navigate(fallbackPath, { replace: true }),
                            }}
                            secondaryAction={{
                                label: 'Quay lại trang trước',
                                onClick: () => navigate(-1),
                            }}
                        />
                    </div>
                </AdminLayout>
            );
        }

        if (user.role === 'Shipper') {
            return (
                <div className={styles.shipperViewport}>
                    <div className={styles.shipperPhone}>
                        <header className={styles.shipperHeader}>
                            <div className={styles.shipperBrandRow}>
                                <span className={styles.shipperBrand}>
                                    ancient<span>BOOK</span>
                                    <i className={styles.shipperDot} />
                                </span>
                                <span className={styles.shipperBadge}>SHIPPER</span>
                            </div>
                            <span className={styles.shipperUser}>
                                {user.fullName || `@${user.username}`}
                            </span>
                        </header>
                        <main className={styles.shipperCenter}>
                            <AccessBlockedCard
                                compact
                                icon={<ShieldAlert size={24} />}
                                badgeText="Không có quyền truy cập (403)"
                                title="Không thể truy cập trang này"
                                message={
                                    <>
                                        Tài khoản hiện tại có vai trò <strong>Shipper</strong>, chỉ được phép truy cập
                                        khu vực giao nhận đơn hàng được phân công.
                                    </>
                                }
                                primaryAction={{
                                    label: 'Về Đơn hàng của tôi',
                                    onClick: () => navigate(fallbackPath, { replace: true }),
                                }}
                                secondaryAction={{
                                    label: 'Quay lại',
                                    onClick: () => navigate(-1),
                                }}
                            />
                        </main>
                    </div>
                </div>
            );
        }

        return (
            <div className={styles.storefrontShell}>
                <TopBar />
                <Header />
                <Navbar />
                <main className={styles.centerStage}>
                    <AccessBlockedCard
                        icon={<Lock size={24} />}
                        badgeText="Không có quyền truy cập (403)"
                        title="Bạn không có quyền truy cập trang này"
                        message={
                            <>
                                Tài khoản hiện tại của bạn đang có vai trò <strong>{user.role}</strong>, không được phép
                                truy cập vào khu vực quản trị hoặc trang nội bộ này.
                            </>
                        }
                        primaryAction={{
                            label: 'Về Trang chủ',
                            onClick: () => navigate(fallbackPath, { replace: true }),
                        }}
                        secondaryAction={{
                            label: 'Quay lại trang trước',
                            onClick: () => navigate(-1),
                        }}
                    />
                </main>
            </div>
        );
    }

    // 3. Hợp lệ -> Render tiếp nội dung của Route con
    return <Outlet />;
};

export default ProtectedRoute;
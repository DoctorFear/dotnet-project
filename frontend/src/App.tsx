import React from 'react';
import { BrowserRouter as Router, Routes, Route, Navigate } from 'react-router-dom';
import { UserProvider } from './context/UserContext';
import ProtectedRoute from './components/common/ProtectedRoute';
import { isMemberPortal, isAdminPortal, isAdminOnlyDomain } from './config/portal';

import HomePage from './pages/HomePage';
import BookDetailPage from './pages/BookDetailPage';
import WishListPage from './pages/WishListPage';
import MyLibraryPage from './pages/MyLibraryPage';
import { CartPage } from './pages/CartPage';
import { CheckoutPage } from './pages/CheckoutPage';
import RefundPage from './pages/RefundPage';
import AdminBookManagementPage from './pages/AdminBookManagementPage';
import AdminSettingsPage from './pages/AdminSettingsPage';
import AdminReportsPage from './pages/AdminReportsPage';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import ForgotPasswordPage from './pages/ForgotPasswordPage';
import ResetPasswordPage from './pages/ResetPasswordPage';
import ProfilePage from './pages/ProfilePage';
import OrderHistoryPage from './pages/OrderHistoryPage';
import OrderDetailPage from './pages/OrderDetailsPage';
import AdminOrderManagementPage from './pages/AdminOrderManagementPage';
import { SePayPaymentPage } from './pages/SePaymentPage';
import ShipperPortalPage from './pages/ShipperPortalPage';
import FulfillmentPage from './pages/FulfillmentPage';
import LoyaltyPage from './pages/LoyaltyPage';
import MemberReviewsPage from './pages/MemberReviewsPage';
import AdminRefundManagementPage from './pages/AdminRefundManagmentPage';
import EbookReaderPage from './pages/EBookReadingPage';
import AdminUserManagementPage from './pages/AdminUserManagementPage';
import AuditLogPage from './pages/AuditLogPage';
import WarehouseLogisticsPage from './pages/WarehouseLogisticsPage';
import StaffShipperManagementPage from './pages/StaffShipperManagementPage';
import OrderTrackingPage from './pages/OrderTrackingPage';
import StaffLiveChatPage from './pages/StaffLiveChatPage';
import { CustomerChatWidget } from './components/features/live-chat/CustomerChatWidget';
import { AlertModalHost } from './components/common/AlertModal';

const WorkflowPreviewPage = import.meta.env.DEV
    ? React.lazy(() => import('./dev/WorkflowPreviewPage'))
    : null;

export const App: React.FC = () => {
    return (
        <UserProvider>
            <Router>
                <Routes>
                    {WorkflowPreviewPage && (
                        <Route
                            path="/preview/huy/:screen?"
                            element={
                                <React.Suspense fallback={<p>Đang mở giao diện...</p>}>
                                    <WorkflowPreviewPage />
                                </React.Suspense>
                            }
                        />
                    )}

                    {/* Shared Auth Routes */}
                    <Route path="/login" element={<LoginPage />} />
                    <Route path="/forgot-password" element={<ForgotPasswordPage />} />
                    <Route path="/reset-password" element={<ResetPasswordPage />} />

                    {/* Admin-only domain root redirects straight to /login */}
                    {isAdminOnlyDomain && (
                        <Route path="/" element={<Navigate to="/login" replace />} />
                    )}

                    {/* Member & Storefront Routes (Active locally AND on Member URL) */}
                    {isMemberPortal && (
                        <>
                            <Route element={<ProtectedRoute allowedRoles={['Member']} allowGuest />}>
                                <Route path="/" element={<HomePage />} />
                                <Route path="/books/:id" element={<BookDetailPage />} />
                                <Route path="/register" element={<RegisterPage />} />
                            </Route>

                            <Route element={<ProtectedRoute allowedRoles={['Member']} />}>
                                <Route path="/reader/:bookId" element={<EbookReaderPage />} />
                                <Route path="/order-tracking" element={<OrderTrackingPage />} />
                                <Route path="/order-tracking/:orderId" element={<OrderTrackingPage />} />
                                <Route path="/cart" element={<CartPage />} />
                                <Route path="/wishlist" element={<WishListPage />} />
                                <Route path="/my-library" element={<MyLibraryPage />} />
                                <Route path="/checkout" element={<CheckoutPage />} />
                                <Route path="/sepay-payment" element={<SePayPaymentPage />} />
                                <Route path="/refund/:orderId" element={<RefundPage />} />
                                <Route path="/profile" element={<ProfilePage />} />
                                <Route path="/order-history" element={<OrderHistoryPage />} />
                                <Route path="/order-history/:id" element={<OrderDetailPage />} />
                                <Route path="/f-point" element={<LoyaltyPage />} />
                                <Route path="/membership" element={<LoyaltyPage membership />} />
                                <Route path="/my-reviews" element={<MemberReviewsPage />} />
                            </Route>
                        </>
                    )}

                    {/* Admin / Staff / Shipper Routes (Active locally AND on Admin Vercel URL) */}
                    {isAdminPortal && (
                        <>
                            <Route element={<ProtectedRoute allowedRoles={['Staff']} />}>
                                <Route path="/admin/books" element={<AdminBookManagementPage />} />
                                <Route path="/staff/books" element={<AdminBookManagementPage />} />
                                <Route path="/admin/warehouse" element={<WarehouseLogisticsPage />} />
                                <Route path="/staff/warehouse" element={<WarehouseLogisticsPage />} />
                                <Route path="/admin/shippers" element={<StaffShipperManagementPage />} />
                                <Route path="/staff/shippers" element={<StaffShipperManagementPage />} />
                                <Route path="/admin/orders" element={<AdminOrderManagementPage />} />
                                <Route path="/staff/orders" element={<AdminOrderManagementPage />} />
                                <Route path="/admin/refunds" element={<AdminRefundManagementPage />} />
                                <Route path="/staff/refunds" element={<AdminRefundManagementPage />} />
                                <Route path="/staff/packing" element={<FulfillmentPage />} />
                                <Route path="/staff/chat" element={<StaffLiveChatPage />} />
                            </Route>

                            <Route element={<ProtectedRoute allowedRoles={['Shipper']} />}>
                                <Route path="/shipper/orders" element={<ShipperPortalPage />} />
                            </Route>

                            <Route element={<ProtectedRoute allowedRoles={['Admin', 'Staff']} />}>
                                <Route path="/admin/settings" element={<AdminSettingsPage />} />
                                <Route path="/admin/reports" element={<AdminReportsPage />} />
                            </Route>

                            <Route element={<ProtectedRoute allowedRoles={['Admin']} />}>
                                <Route path="/admin/users" element={<AdminUserManagementPage />} />
                                <Route path="/admin/audit-logs" element={<AuditLogPage />} />
                            </Route>
                        </>
                    )}

                    {/* Fallback route */}
                    <Route
                        path="*"
                        element={<Navigate to={isAdminOnlyDomain ? '/login' : '/'} replace />}
                    />
                </Routes>

                {!isAdminOnlyDomain && <CustomerChatWidget />}
                <AlertModalHost />
            </Router>
        </UserProvider>
    );
};

export default App;
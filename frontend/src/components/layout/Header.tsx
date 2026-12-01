import React, { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import styles from './Header.module.css';
import Badge from '../common/Badge';
import { useUser } from '../../context/UserContext';
import { useAuthAction } from '../../hooks/useAuthAction';
import { LogoutConfirmModal } from '../common/LogoutConfirmModal';
import { Search, Heart, ShoppingBag, User } from 'lucide-react';
import { getCart } from '../../services/bookCartService';

export interface HeaderProps {
    wishlistCount?: number;
    cartCount?: number;
    showSearch?: boolean;
    realtimeSearch?: boolean;
    onSearch?: (keyword: string) => void;
    initialSearch?: string;
    onNavigateHome?: () => void;
    onNavigateWishlist?: () => void;
    onNavigateCart?: () => void;
    onNavigateProfile?: () => void;
    onNavigateOrders?: () => void;
    onNavigateLibrary?: () => void;
    className?: string;
}

export const Header: React.FC<HeaderProps> = ({
    wishlistCount = 0,
    cartCount: passedCartCount = 0,
    showSearch = true,
    realtimeSearch = false,
    onSearch,
    initialSearch = '',
    onNavigateHome,
    onNavigateWishlist,
    onNavigateCart,
    onNavigateProfile,
    onNavigateOrders,
    onNavigateLibrary,
    className = '',
}) => {
    const navigate = useNavigate();
    const location = useLocation();
    const { isLoggedIn, user } = useUser();
    const isAuthRoute = ['/login', '/register', '/forgot-password', '/reset-password'].includes(location.pathname);
    const showAuthenticated = isLoggedIn && !isAuthRoute;
    const { isLoading: isLoggingOut, handleLogout } = useAuthAction();
    const [isLogoutModalOpen, setIsLogoutModalOpen] = useState(false);
    const [searchKeyword, setSearchKeyword] = useState(initialSearch);
    const [userMenuOpen, setUserMenuOpen] = useState(false);
    const userMenuRef = useRef<HTMLDivElement>(null);
    const searchTimerRef = useRef<number | null>(null);

    // Đồng bộ lại từ khóa hiển thị khi bộ lọc được reset từ bên ngoài
    useEffect(() => {
        setSearchKeyword(initialSearch);
    }, [initialSearch]);

    // Dọn timer tìm kiếm realtime khi component unmount
    useEffect(() => {
        return () => {
            if (searchTimerRef.current !== null) {
                window.clearTimeout(searchTimerRef.current);
            }
        };
    }, []);

    useEffect(() => {
        if (!userMenuOpen) return;
        const closeOutside = (event: PointerEvent) => {
            if (!userMenuRef.current?.contains(event.target as Node)) setUserMenuOpen(false);
        };
        const closeOnEscape = (event: KeyboardEvent) => {
            if (event.key === 'Escape') setUserMenuOpen(false);
        };
        document.addEventListener('pointerdown', closeOutside);
        document.addEventListener('keydown', closeOnEscape);
        return () => {
            document.removeEventListener('pointerdown', closeOutside);
            document.removeEventListener('keydown', closeOnEscape);
        };
    }, [userMenuOpen]);

    const [cartCount, setCartCount] = useState<number>(passedCartCount);

    useEffect(() => {
        const handleCartUpdate = (e: Event) => {
            const detail = (e as CustomEvent).detail;
            
            if (typeof detail === 'number') {
                setCartCount(detail);
            } else {
                fetchCartCount();
            }
        };

        window.addEventListener('cartUpdated', handleCartUpdate);
        
        return () => {
            window.removeEventListener('cartUpdated', handleCartUpdate);
        };
    }, [isLoggedIn, passedCartCount]);

    const fetchCartCount = async () => {
        if (!showAuthenticated || user?.role !== 'Member') {
            setCartCount(0);
            return;
        }
        try {
            const data = await getCart();
            setCartCount(data.items.length);
        } catch (error: any) {
            console.error(error.message || 'Lỗi khi tải giỏ hàng');
        }
    };

    useEffect(() => {
        fetchCartCount();
    }, [showAuthenticated]);

    const handleSearchChange = (nextValue: string) => {
        setSearchKeyword(nextValue);
        if (!realtimeSearch) return;

        if (searchTimerRef.current !== null) {
            window.clearTimeout(searchTimerRef.current);
            searchTimerRef.current = null;
        }

        const trimmed = nextValue.trim();
        if (!trimmed) {
            onSearch?.('');
            return;
        }

        searchTimerRef.current = window.setTimeout(() => {
            searchTimerRef.current = null;
            onSearch?.(trimmed);
        }, 250);
    };

    const handleSearchTrigger = () => {
        if (searchTimerRef.current !== null) {
            window.clearTimeout(searchTimerRef.current);
            searchTimerRef.current = null;
        }
        onSearch?.(searchKeyword.trim());
    };

    const handleHomeClick = () => {
        if (onNavigateHome) onNavigateHome();
        else navigate('/');
    };

    const handleWishlistClick = (e: React.MouseEvent) => {
        e.preventDefault();
        if (!isLoggedIn) {
            navigate('/login', { state: { from: { pathname: '/wishlist', search: '' } } });
            return;
        }
        if (onNavigateWishlist) onNavigateWishlist();
        else navigate('/wishlist');
    };

    const handleLibraryClick = (e: React.MouseEvent) => {
        e.preventDefault();
        if (!isLoggedIn) {
            navigate('/login');
            return;
        }
        if (onNavigateLibrary) onNavigateLibrary();
        else navigate('/my-library');
    };

    const handleCartClick = () => {
        if (onNavigateCart) onNavigateCart();
        else navigate('/cart');
    };

    const handleNavigateOrders = (e: React.MouseEvent) => {
        e.preventDefault();
        if (!isLoggedIn) {
            navigate('/login');
            return;
        }
        if (onNavigateOrders) onNavigateOrders();
        else navigate('/order-history');
    };

    return (
        <header className={`${styles.storeHeader} ${className}`}>
            <div className={styles.navbarMain}>
                <div className={styles.brandLogo} onClick={handleHomeClick} style={{ cursor: 'pointer' }}>
                    ancient<span className={styles.bookText}>BOOK</span>
                    <span className={styles.accentDot}></span>
                </div>

                {showSearch && (
                    <div className={styles.searchContainer}>
                        <input
                            type="text"
                            className={styles.searchInput}
                            placeholder="Tìm sách cổ điển, tác giả, NXB hoặc mã ISBN..."
                            value={searchKeyword}
                            onChange={(e) => handleSearchChange(e.target.value)}
                            onKeyDown={(e) => e.key === 'Enter' && handleSearchTrigger()}
                        />
                        <button type="button" className={styles.searchBtn} title="Tìm kiếm" onClick={handleSearchTrigger}>
                            <Search />
                        </button>
                    </div>
                )}

                <div className={styles.navActions}>
                    {showAuthenticated && user?.role === 'Member' && <>
                    <span className={styles.navActionLink} title="Sách yêu thích" onClick={handleWishlistClick} style={{ cursor: 'pointer' }}>
                        <Heart />
                        <span>Yêu thích</span>
                        {showAuthenticated && <Badge count={wishlistCount} variant="count" />}
                    </span>

                    <span className={styles.navActionLink} title="Giỏ hàng" onClick={handleCartClick} style={{ cursor: 'pointer' }}>
                        <ShoppingBag />
                        <span>Giỏ hàng</span>
                        <Badge count={cartCount} variant="count" />
                    </span>
                    </>}

                    <div className={styles.userMenuWrapper} ref={userMenuRef}>
                        <button
                            type="button"
                            className={styles.userDropdownTrigger}
                            aria-expanded={userMenuOpen}
                            aria-controls="account-navigation"
                            onClick={() => setUserMenuOpen(!userMenuOpen)}
                        >
                            <img
                                src={
                                    (showAuthenticated && user?.avatarUrl) ||
                                    'https://media.istockphoto.com/id/2149922267/vector/user-icon.jpg?s=612x612&w=0&k=20&c=i6jYPfB1pWjK8pll6YRxAK9fgBmf65-w5wbKH9R1dyQ='
                                }
                                className={styles.userAvatarTiny}
                                alt="Avatar"
                            />
                            <span className={styles.userNameText}>
                                {showAuthenticated ? user?.fullName || user?.username : 'Tài khoản'}
                            </span>
                            <User />
                        </button>

                        <ul
                            id="account-navigation"
                            className={`${styles.userDropdownMenu} ${userMenuOpen ? styles.userDropdownMenuOpen : ''}`}
                            onClick={() => setUserMenuOpen(false)}
                        >
                            {showAuthenticated ? (
                                <>
                                    {user?.role === 'Admin' && <li className={styles.dropdownItemLink} onClick={() => navigate('/admin/reports')}>Thống kê & Báo cáo</li>}
                                    {(user?.role === 'Admin' || user?.role === 'Staff') && (
                                        <li className={styles.dropdownItemLink} onClick={() => navigate(user.role === 'Staff' ? '/staff/books' : '/admin/settings')}>
                                            {user.role === 'Staff' ? 'Quản lý sách' : 'Cài đặt hệ thống'}
                                        </li>
                                    )}
                                    <li className={styles.dropdownItemLink} onClick={onNavigateProfile || (() => navigate('/profile'))}>
                                        Hồ sơ & Đổi mật khẩu
                                    </li>
                                    <li className={styles.dropdownItemLink} onClick={handleLibraryClick}>Tủ sách của tôi</li>
                                    <li className={styles.dropdownItemLink} onClick={handleNavigateOrders}>Lịch sử đơn đặt sách</li>
                                    {user?.role === 'Member' && <>
                                        <li className={styles.dropdownItemLink} onClick={() => navigate('/f-point')}>Ví F-Point</li>
                                        <li className={styles.dropdownItemLink} onClick={() => navigate('/membership')}>Hạng thành viên</li>
                                        <li className={styles.dropdownItemLink} onClick={() => navigate('/my-reviews')}>Đánh giá của tôi</li>
                                    </>}
                                    {user?.role === 'Shipper' && <li className={styles.dropdownItemLink} onClick={() => navigate('/shipper/orders')}>Đơn hàng được phân công</li>}
                                    <li 
                                        className={styles.dropdownItemLinkDanger} 
                                        onClick={() => {
                                            setUserMenuOpen(false);
                                            setIsLogoutModalOpen(true);
                                        }}
                                    >
                                        Đăng xuất tài khoản
                                    </li>
                                </>
                            ) : (
                                <>
                                    <li className={styles.dropdownItemLink} onClick={() => navigate('/login')}>Đăng nhập</li>
                                    <li className={styles.dropdownItemLink} onClick={() => navigate('/register')}>Đăng ký tài khoản</li>
                                </>
                            )}
                        </ul>
                    </div>
                </div>
            </div>

            <LogoutConfirmModal
                isOpen={isLogoutModalOpen}
                isLoading={isLoggingOut}
                onClose={() => setIsLogoutModalOpen(false)}
                onConfirm={async () => {
                    await handleLogout();
                    setIsLogoutModalOpen(false);
                }}
            />
        </header>
    );
};

export default Header;

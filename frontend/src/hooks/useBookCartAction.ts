import { useCallback, useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useUser } from '../context/UserContext';
import { addBookToCart, deleteItemsCart, getCart, updateCart } from '../services/bookCartService';
import type { BookPurchaseSelection, PurchasableBook } from '../types/bookPurchase';
import type { ToastMessage } from '../components/common/ToastNotification';

export const useBookCartAction = (notify: (message: string, type?: ToastMessage['type']) => void) => {
    const { isLoggedIn, user } = useUser();
    const navigate = useNavigate();
    const location = useLocation();
    const [isSubmitting, setIsSubmitting] = useState(false);
    const [loginPromptOpen, setLoginPromptOpen] = useState(false);
    const pending = useRef(false);
    
    const submitPurchase = async (book: PurchasableBook, selection: BookPurchaseSelection) => {
        // Khách chưa đăng nhập gợi ý đăng nhập đồng nhất cho cả 3 hình thức
        if (!isLoggedIn) {
            setLoginPromptOpen(true);
            return false;
        }
        if (user?.role !== 'Member') {
            notify('Chức năng giỏ hàng dành cho tài khoản khách hàng.', 'info');
            return false;
        }
        if (pending.current) return false;
        pending.current = true;
        setIsSubmitting(true);
        try {
            await addBookToCart(book, selection);
            notify(`Đã thêm ${book.title} vào giỏ hàng.`, 'success');
            
            window.dispatchEvent(new CustomEvent('cartUpdated'));
            
            return true;
        } catch (error) {
            notify(error instanceof Error ? error.message : 'Không thể thêm sách vào giỏ hàng.', 'error');
            return false;
        } finally {
            pending.current = false;
            setIsSubmitting(false);
        }
    };
    
    return {
        isSubmitting,
        submitPurchase,
        loginPromptOpen,
        closeLoginPrompt: () => setLoginPromptOpen(false),
        goToLogin: () => {
            setLoginPromptOpen(false);
            navigate('/login', { state: { from: location } });
        },
    };
};

export const useCartData = () => {
    const [items, setItems] = useState<any[]>([]);
    const [loading, setLoading] = useState<boolean>(true);
    const [error, setError] = useState<string | null>(null);

    const loadCart = useCallback(async (silent = false) => {
        try {
            if (!silent) setLoading(true);
            setError(null);
            const data = await getCart();
            
            const mappedItems = data.items.map((item: any) => ({
                ...item,
            }));
            
            setItems(mappedItems);
            
            window.dispatchEvent(new CustomEvent('cartUpdated', { detail: mappedItems.length }));
            
        } catch (err: any) {
            setError(err.message || 'Đã xảy ra lỗi khi tải giỏ hàng.');
        } finally {
            if (!silent) setLoading(false);
        }
    }, []);

    useEffect(() => {
        loadCart();
    }, [loadCart]);

    const updateItemQty = async (cartItemId: number, newQuantity: number, purchaseType: number, rentalDuration?: number | null, isSelected?: Boolean) => {
        await updateCart(cartItemId, { quantity: newQuantity, purchaseType, rentalDuration, isSelected });
        await loadCart(true);
    };

    const removeCartItem = async (cartItemId: number) => {
        await deleteItemsCart(cartItemId);
        await loadCart(true);
    };

    return {
        items,
        setItems,
        loading,
        error,
        reloadCart: loadCart,
        updateItemQty,
        removeCartItem
    };
};
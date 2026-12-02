import React, { useState } from 'react';
import styles from './CartPage.module.css';
import { useCartData } from '../hooks/useBookCartAction';
import TopBar from '../components/layout/TopBar';
import Header from '../components/layout/Header';
import { CartItemCard } from '../components/common/CartItemCard';
import { MoveLeft } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { updateCart } from '../services/bookCartService';
import ToastNotification from '../components/common/ToastNotification';
import { useToastNotifications } from '../hooks/useToastNotifications';

export const CartPage: React.FC = () => {
    const { items, setItems, loading, error, reloadCart, updateItemQty, removeCartItem } = useCartData();
    const { toasts, notify, dismissToast } = useToastNotifications();
    const [itemToDelete, setItemToDelete] = useState<number | null>(null);

    const allSelected = items.length > 0 && items.every((item) => item.isSelected);

    const navigate = useNavigate();

    // Cập nhật cài đặt hoặc số lượng của một sản phẩm trong giỏ hàng
    const updateItemSettings = async (
        id: number,
        updates: { quantity?: number; purchaseType?: number; rentalDuration?: number | null, isSelected?: boolean }
    ) => {
        const item = items.find((i) => i.cartItemId === id);
        if (!item) return;

        const newQty = updates.quantity !== undefined ? updates.quantity : item.quantity;
        const newType = updates.purchaseType !== undefined ? updates.purchaseType : item.purchaseType;
        const newSelected = updates.isSelected !== undefined ? updates.isSelected : item.isSelected;
        
        let newDuration = item.rentalDuration;
        if (newType === 2) {
            newDuration = updates.rentalDuration !== undefined ? updates.rentalDuration : (item.rentalDuration || 1);
        } else {
            newDuration = null;
        }

        if (newQty < 1 && newType === 1) return;

        const effectiveQty = (newType === 2 || newType === 3) ? 1 : newQty;

        setItems(
            items.map((i) =>
                i.cartItemId === id
                    ? { ...i, quantity: effectiveQty, purchaseType: newType, rentalDuration: newDuration, isSelected: newSelected }
                    : i
            )
        );

        try {
            await updateItemQty(id, effectiveQty, newType, newDuration, newSelected);
        } catch (e) {
            notify(
                e instanceof Error ? e.message : 'Không thể cập nhật sản phẩm trong giỏ hàng.',
                'error'
            );
            await reloadCart();
        }
    };

    // Chọn hoặc bỏ chọn tất cả sản phẩm trong giỏ hàng
    const toggleSelectAll = async () => {
        const nextState = !allSelected;
        setItems((prev) => prev.map((i) => ({ ...i, isSelected: nextState })));
        try {
            await Promise.all(
                items.map((i) =>
                    updateCart(i.cartItemId, {
                        quantity: i.quantity,
                        purchaseType: i.purchaseType,
                        rentalDuration: i.rentalDuration,
                        isSelected: nextState,
                    })
                )
            );
        } catch (e) {
            console.error(e);
        }
    };

    // Chọn hoặc bỏ chọn một sản phẩm trong giỏ hàng
    const toggleSelectItem = (id: number, isSelected: boolean) => {
        const item = items.find((i) => i.cartItemId === id);
        if (item) updateItemSettings(id, { isSelected });
    };

    const adjustQty = (id: number, delta: number) => {
        const item = items.find((i) => i.cartItemId === id);
        if (!item) return;
        const targetQty = item.quantity + delta;
        if (targetQty < 1) return;
        if (delta > 0 && item.stockQuantity !== undefined && targetQty > item.stockQuantity) {
            notify(`Số lượng sách trong kho không đủ đáp ứng (Hiện còn: ${item.stockQuantity} cuốn)!`, 'error');
            return;
        }
        updateItemSettings(id, { quantity: targetQty });
    };

    const handleFormatChange = (id: number, type: number) => {
        updateItemSettings(id, { purchaseType: type });
    };

    const handleDurationChange = (id: number, duration: number) => {
        updateItemSettings(id, { rentalDuration: duration });
    };

    const removeItem = (id: number) => {
        setItemToDelete(id);
    };

    const confirmRemove = async () => {
        if (itemToDelete === null) return;
        const id = itemToDelete;
        setItemToDelete(null);
        setItems(items.filter((i) => i.cartItemId !== id));
        try {
            await removeCartItem(id);
        } catch (e) {
            notify(
                e instanceof Error ? e.message : 'Không thể xóa sản phẩm khỏi giỏ hàng.',
                'error'
            );
            await reloadCart();
        }
    };

    const handleCheckout = () => {
        const selectedItems = items.filter((i) => i.isSelected);
        if (selectedItems.length === 0) {
            notify('Vui lòng chọn ít nhất một sản phẩm trong giỏ để tiếp tục đặt hàng!', 'error');
            return;
        }
        navigate('/checkout', { state: { selectedItems } });
    };

    const selectedItems = items.filter((i) => i.isSelected);
    const totalPrice = selectedItems.reduce((sum, i) => sum + (i.unitPrice * i.quantity), 0);

    if (loading) return <div style={{ textAlign: 'center', padding: '24px' }}>Đang tải giỏ hàng...</div>;
    if (error) return <div style={{ textAlign: 'center', color: 'red', padding: '24px' }}>{error}</div>;

    return (
        <div className={styles.cartBody}>
            <ToastNotification toasts={toasts} onClose={dismissToast} />
            <TopBar />
            <Header />

            {/* Main Container */}
            <main className={styles.cartPageContainer}>
                <a href="/" onClick={(e) => { e.preventDefault(); navigate("/"); }} className={styles.backToShop}>
                    <MoveLeft width={10} height={10} />
                    <span>Tiếp tục mua sắm sách khác</span>
                </a>

                <section className={styles.cartMainBox}>
                <div className={styles.cartBoxHeader}>
                    <label className={styles.selectAllLabel}>
                    <input
                        type="checkbox"
                        checked={allSelected}
                        onChange={toggleSelectAll}
                        disabled={items.length === 0}
                    />
                    <span>Chọn tất cả sản phẩm ({items.length} cuốn)</span>
                    </label>
                    <span style={{ fontSize: '12px', color: '#5b6e99' }}>Đơn giá & Tùy chọn</span>
                </div>

                <div className={styles.cartItemsList}>
                    {items.length === 0 ? (
                    <div style={{ textAlign: 'center', padding: '24px', color: '#5b6e99' }}>
                        Giỏ hàng của bạn đang trống!
                    </div>
                    ) : (
                    items.map((item) => (
                        <CartItemCard 
                            key={item.cartItemId}
                            item={item}
                            onSelect={toggleSelectItem}
                            onFormatChange={handleFormatChange}
                            onDurationChange={handleDurationChange}
                            onQtyChange={adjustQty}
                            onRemove={removeItem}
                        />
                    ))
                    )}
                </div>
                </section>

                <section className={styles.cartSummaryFooter}>
                <div className={styles.summaryLeftInfo}>
                    <span>Đã chọn <strong>{selectedItems.length}</strong> sản phẩm thanh toán</span>
                    <div>Tổng tiền tạm tính: <strong>{totalPrice.toLocaleString('vi-VN')} đ</strong></div>
                </div>
                <button
                    className={`${styles.btnProceedCheckout} ${selectedItems.length === 0 ? styles.disabled : ''}`}
                    onClick={handleCheckout}
                >
                    Tiến hành đặt mua ({selectedItems.length} sản phẩm)
                </button>
                </section>
            </main>

            {itemToDelete !== null && (
                <div
                    style={{
                        position: 'fixed',
                        inset: 0,
                        backgroundColor: 'rgba(7, 18, 51, 0.45)',
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'center',
                        zIndex: 9999,
                    }}
                    onClick={() => setItemToDelete(null)}
                >
                    <div
                        style={{
                            background: '#ffffff',
                            borderRadius: '12px',
                            padding: '24px 28px',
                            maxWidth: '400px',
                            width: '90%',
                            boxShadow: '0 8px 30px rgba(0, 0, 0, 0.2)',
                            border: '1px solid #dce6f7',
                        }}
                        onClick={(e) => e.stopPropagation()}
                    >
                        <h3 style={{ margin: '0 0 10px', fontSize: '17px', fontWeight: 700, color: '#071233' }}>
                            Xác nhận xóa sản phẩm
                        </h3>
                        <p style={{ margin: '0 0 20px', fontSize: '14px', color: '#4b5563', lineHeight: '1.5' }}>
                            Bạn có chắc muốn xóa sản phẩm này khỏi giỏ hàng?
                        </p>
                        <div style={{ display: 'flex', gap: '10px', justifyContent: 'flex-end' }}>
                            <button
                                type="button"
                                onClick={() => setItemToDelete(null)}
                                style={{
                                    padding: '8px 16px',
                                    border: '1px solid #dce6f7',
                                    borderRadius: '6px',
                                    background: '#f8fafc',
                                    color: '#475569',
                                    cursor: 'pointer',
                                    fontWeight: 600,
                                }}
                            >
                                Hủy
                            </button>
                            <button
                                type="button"
                                onClick={confirmRemove}
                                style={{
                                    padding: '8px 16px',
                                    border: 'none',
                                    borderRadius: '6px',
                                    background: '#dc2626',
                                    color: '#ffffff',
                                    cursor: 'pointer',
                                    fontWeight: 600,
                                }}
                            >
                                Xóa
                            </button>
                        </div>
                    </div>
                </div>
            )}
        </div>
    );
};
import React, { useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import styles from './CheckoutPage.module.css';
import TopBar from '../components/layout/TopBar';
import Header from '../components/layout/Header';
import { useCheckout } from '../hooks/useCheckout';
import type { CheckoutItem } from '../hooks/useCheckout';
import { getCart } from '../services/bookCartService';
import { Clock } from 'lucide-react';
import BookCover from '../components/common/BookCover';
import CheckoutPointsPanel from '../components/features/checkout/CheckoutPointsPanel';

export const CheckoutPage: React.FC = () => {
    const location = useLocation();
    const navigate = useNavigate();
    const stateItems = useMemo<CheckoutItem[]>(() => {
        const state = location.state as { selectedItems?: CheckoutItem[] } | null;
        return Array.isArray(state?.selectedItems) ? state.selectedItems : [];
    }, [location.state]);

    const [fallbackItems, setFallbackItems] = useState<CheckoutItem[]>([]);
    const [isResolvingCart, setIsResolvingCart] = useState(stateItems.length === 0);
    const [missingAddressModalDismissed, setMissingAddressModalDismissed] = useState(false);

    const cartItems = stateItems.length > 0 ? stateItems : fallbackItems;

    const hasOnlineItem = cartItems.some((item) =>
        item.purchaseType === 2 ||
        item.purchaseType === '2' ||
        item.purchaseType === 'Rental' ||
        item.purchaseType === 3 ||
        item.purchaseType === '3' ||
        item.purchaseType === 'EBook' ||
        !!item.rentalDuration
    );

    const hasPhysicalItem = cartItems.some((item) => {
        const pType = String(item.purchaseType ?? '').toLowerCase();
        return pType === '1' || pType === 'physical';
    });

    const {
        addresses,
        selectedAddrId,
        setSelectedAddrId,
        isLoadingAddresses,
        paymentMethod,
        setPaymentMethod,
        pointsEnabled,
        setPointsEnabled,
        pointsUsed,
        pointsInput,
        userMaxPoints,
        availablePoints,
        pendingPoints,
        pointsLoading,
        pointsMessage,
        pointsValidationError,
        pointsLoadError,
        handlePointsInputChange,
        applyPoints,
        selectSuggestedPoints,
        selectMaximumPoints,
        clearPoints,
        shippingFee,
        subTotal,
        discountVal,
        finalTotal,
        isProcessing,
        isSuccessModalOpen,
        setIsSuccessModalOpen,
        orderCode,
        submitCheckout
    } = useCheckout(cartItems);

    useEffect(() => {
        if (stateItems.length > 0) {
            setIsResolvingCart(false);
            return;
        }
        let cancelled = false;
        (async () => {
            try {
                const res = await getCart();
                const rawItems = Array.isArray(res?.items) ? res.items : Array.isArray(res?.data?.items) ? res.data.items : [];
                const selected = rawItems.filter((item: CheckoutItem & { isSelected?: boolean }) => item.isSelected);
                const resolved = selected.length > 0 ? selected : rawItems;
                if (cancelled) return;
                if (resolved.length === 0) {
                    navigate('/cart', { replace: true });
                } else {
                    setFallbackItems(resolved);
                    setIsResolvingCart(false);
                }
            } catch {
                if (!cancelled) {
                    navigate('/cart', { replace: true });
                }
            }
        })();
        return () => {
            cancelled = true;
        };
    }, [stateItems, navigate]);

    useEffect(() => {
        if (hasOnlineItem && paymentMethod === 'cod') {
            setPaymentMethod('sepay');
        }
    }, [hasOnlineItem, paymentMethod, setPaymentMethod]);

    const renderPurchaseFormat = (item: CheckoutItem) => {
        const isRental = item.purchaseType === 2 || item.purchaseType === '2' || item.purchaseType === 'Rental' || !!item.rentalDuration;
        const isEbook = item.purchaseType === 3 || item.purchaseType === '3' || item.purchaseType === 'EBook';

        if (isRental) {
            const durationMap: Record<string | number, string> = {
                1: '1 Tuần (7 ngày)',
                2: '1 Tháng (30 ngày)',
                3: '1 Năm (365 ngày)',
                'Weekly': '1 Tuần (7 ngày)',
                'Monthly': '1 Tháng (30 ngày)',
                'Yearly': '1 Năm (365 ngày)',
            };
            const durationText = item.rentalDuration ? (durationMap[item.rentalDuration] || `${item.rentalDuration}`) : '1 Tuần (7 ngày)';

            return (
                <div className={styles.formatWrapper}>
                    <span className={styles.badgeEbook}>Thuê đọc E-Book</span>
                    <span className={styles.metaDuration}>
                        <Clock size={14} />
                        <div>Thời hạn thuê: <strong>{durationText}</strong></div>
                    </span>
                </div>
            );
        }

        if (isEbook) {
            return (
                <div className={styles.formatWrapper}>
                    <span className={styles.badgeEbook}>E-Book Online</span>
                    <span className={styles.metaDuration}>
                        <div>Hình thức: <strong>Sở hữu vĩnh viễn</strong></div>
                    </span>
                </div>
            );
        }

        return (
            <div className={styles.formatWrapper}>
                <span className={styles.badgePhysical}>Sách vật lý</span>
                <span className={styles.metaQty}>
                    Số lượng đặt: <strong>x{item.quantity}</strong> cuốn
                </span>
            </div>
        );
    };

    if (isResolvingCart && cartItems.length === 0) {
        return (
            <div className={styles.checkoutBody}>
                <TopBar />
                <Header />
                <main className={styles.checkoutContainer}>
                    <div style={{ padding: '40px', textAlign: 'center', width: '100%' }}>
                        Đang tải thông tin thanh toán...
                    </div>
                </main>
            </div>
        );
    }

    return (
        <div className={styles.checkoutBody}>
            <TopBar />
            <Header />

            <main className={styles.checkoutContainer}>
                <div className={styles.checkoutLeftColumn}>
                    <a href="/cart" onClick={(e) => { e.preventDefault(); navigate(-1); }} className={styles.backToShop}>
                        ← Quay lại
                    </a>

                    {hasPhysicalItem ? (
                        <section className={styles.checkoutCard}>
                            <div className={styles.checkoutCardTitle}>
                                <span>Thông tin người nhận sách</span>
                            </div>

                            <div className={styles.addressOptionsList}>
                                {isLoadingAddresses ? (
                                    <p style={{ fontSize: '14px', color: '#5b6e99' }}>Đang tải địa chỉ nhận hàng...</p>
                                ) : addresses.length === 0 ? (
                                    <div style={{ padding: '12px', border: '1px dashed #cbd5e1', borderRadius: '8px' }}>
                                        <p style={{ fontSize: '14px', color: '#475569', marginBottom: '8px' }}>
                                            Bạn chưa có địa chỉ nhận hàng nào trong hồ sơ.
                                        </p>
                                        <button
                                            type="button"
                                            onClick={() => navigate('/profile')}
                                            style={{
                                                padding: '6px 12px',
                                                backgroundColor: '#0B409C',
                                                color: '#fff',
                                                border: 'none',
                                                borderRadius: '6px',
                                                cursor: 'pointer',
                                                fontSize: '13px',
                                            }}
                                        >
                                            Cập nhật địa chỉ ngay
                                        </button>
                                    </div>
                                ) : (
                                    addresses.map((addr) => (
                                        <label
                                            key={addr.id}
                                            className={`${styles.addressCardItem} ${selectedAddrId === addr.id ? styles.active : ''}`}
                                        >
                                            <input
                                                type="radio"
                                                name="shippingAddress"
                                                checked={selectedAddrId === addr.id}
                                                onChange={() => setSelectedAddrId(addr.id)}
                                            />
                                            <div className={styles.addressCardContent}>
                                                <div className={styles.addressCardHeader} style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                                                    <strong>{addr.name}</strong>
                                                    {addr.isDefault && (
                                                        <span
                                                            style={{
                                                                fontSize: '11px',
                                                                padding: '2px 6px',
                                                                backgroundColor: '#e0f2fe',
                                                                color: '#0369a1',
                                                                borderRadius: '4px',
                                                                fontWeight: 600,
                                                            }}
                                                        >
                                                            Mặc định
                                                        </span>
                                                    )}
                                                </div>
                                                <p className={styles.addressPhone}>{addr.phone} • {addr.email}</p>
                                                <p className={styles.addressText}>{addr.address}</p>
                                            </div>
                                        </label>
                                    ))
                                )}
                            </div>

                            <div className={styles.checkoutCardTitle} style={{ marginTop: '24px' }}>
                                <span>Danh sách sản phẩm trong đơn</span>
                            </div>

                            <div className={styles.cartItemsFullList}>
                                {cartItems.map((item, idx) => {
                                    const isPhysical = String(item.purchaseType ?? '').toLowerCase() === '1' || String(item.purchaseType ?? '').toLowerCase() === 'physical';
                                    const hasBonusEbook = isPhysical && (item.isEBookAvailable ?? true);

                                    if (isResolvingCart && cartItems.length === 0) {
        return (
            <div className={styles.checkoutBody}>
                <TopBar />
                <Header />
                <main className={styles.checkoutContainer}>
                    <div style={{ padding: '40px', textAlign: 'center', width: '100%' }}>
                        Đang tải thông tin thanh toán...
                    </div>
                </main>
            </div>
        );
    }

    return (
                                        <React.Fragment key={item.cartItemId || `${item.bookId}-${idx}`}>
                                            <div className={styles.cartItemCard}>
                                                <BookCover src={item.coverImg} className={styles.cartItemImg} title={item.title} />
                                                <div className={styles.cartItemInfo}>
                                                    <h4 className={styles.cartItemTitle}>{item.title}</h4>
                                                    <div className={styles.cartItemQtyPrice}>
                                                        {renderPurchaseFormat(item)}
                                                        <strong style={{ color: '#0B409C' }}>{item.unitPrice?.toLocaleString('vi-VN')} đ</strong>
                                                    </div>
                                                </div>
                                            </div>
                                            {hasBonusEbook && (
                                                <div
                                                    className={styles.cartItemCard}
                                                    style={{
                                                        marginLeft: '20px',
                                                        backgroundColor: '#f8fafc',
                                                        borderLeft: '3px solid #10b981',
                                                        padding: '10px 14px'
                                                    }}
                                                >
                                                    <div className={styles.cartItemInfo}>
                                                        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                                                            <span style={{ fontSize: '12px', fontWeight: 700, color: '#059669', backgroundColor: '#d1fae5', padding: '2px 8px', borderRadius: '4px' }}>
                                                                🎁 Quà tặng kèm
                                                            </span>
                                                            <h5 style={{ margin: 0, fontSize: '13px', color: '#334155' }}>
                                                                Bản quyền E-Book đọc trực tuyến vĩnh viễn
                                                            </h5>
                                                        </div>
                                                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: '4px' }}>
                                                            <span style={{ fontSize: '12px', color: '#64748b' }}>Theo ấn bản sách in vật lý</span>
                                                            <strong style={{ color: '#059669', fontSize: '13px' }}>0 đ (Miễn phí)</strong>
                                                        </div>
                                                    </div>
                                                </div>
                                            )}
                                        </React.Fragment>
                                    );
                                })}
                            </div>
                        </section>
                    ) : (
                        <section className={styles.checkoutCard}>
                            <div style={{ padding: '16px', backgroundColor: '#f0fdf4', border: '1px solid #bbf7d0', borderRadius: '8px', marginBottom: '20px' }}>
                                <div className={styles.checkoutCardTitle} style={{ borderBottom: '1px solid #bbf7d0', paddingBottom: '8px', marginBottom: '10px' }}>
                                    <span style={{ color: '#166534', display: 'flex', alignItems: 'center', gap: '8px' }}>
                                        ✨ Hình thức nhận ấn bản số (E-Book)
                                    </span>
                                </div>
                                <div style={{ fontSize: '13.5px', color: '#15803d', lineHeight: '1.6' }}>
                                    <p style={{ margin: '0 0 6px 0' }}>
                                        • Đơn hàng của bạn chỉ bao gồm <strong>sách điện tử E-Book / Thuê đọc online</strong>.
                                    </p>
                                    <p style={{ margin: '0 0 6px 0' }}>
                                        • Không cần địa chỉ giao nhận vật lý – <strong>Phí vận chuyển: 0 đ</strong>.
                                    </p>
                                    <p style={{ margin: 0 }}>
                                        • Quyền đọc sách sẽ được kích hoạt trực tiếp vào <strong>Tủ sách cá nhân</strong> của tài khoản ngay sau khi thanh toán thành công!
                                    </p>
                                </div>
                            </div>

                            <div className={styles.checkoutCardTitle}>
                                <span>Danh sách sản phẩm trong đơn</span>
                            </div>

                            <div className={styles.cartItemsFullList}>
                                {cartItems.map((item, idx) => (
                                    <div key={item.cartItemId || `${item.bookId}-${idx}`} className={styles.cartItemCard}>
                                        <BookCover src={item.coverImg} className={styles.cartItemImg} title={item.title} />
                                        <div className={styles.cartItemInfo}>
                                            <h4 className={styles.cartItemTitle}>{item.title}</h4>
                                            <div className={styles.cartItemQtyPrice}>
                                                {renderPurchaseFormat(item)}
                                                <strong style={{ color: '#0B409C' }}>{item.unitPrice?.toLocaleString('vi-VN')} đ</strong>
                                            </div>
                                        </div>
                                    </div>
                                ))}
                            </div>
                        </section>
                    )}
                </div>

                <div className={styles.checkoutRightColumn}>
                    <section className={styles.checkoutCard}>
                        <div className={styles.checkoutCardTitle}><span>Phương thức thanh toán</span></div>
                        <div className={styles.paymentOptionsList}>
                            {!hasOnlineItem && (
                                <label className={styles.paymentOptionItem}>
                                    <input type="radio" value="cod" checked={paymentMethod === 'cod'} onChange={() => setPaymentMethod('cod')} />
                                    <div><h4>Thanh toán khi nhận hàng (COD)</h4></div>
                                </label>
                            )}
                            {/* Add SePay Option */}
                            <label className={styles.paymentOptionItem}>
                                <input type="radio" value="sepay" checked={paymentMethod === 'sepay'} onChange={() => setPaymentMethod('sepay')} />
                                <div><h4>Chuyển khoản ngân hàng (SePay)</h4></div>
                            </label>
                        </div>

                        <CheckoutPointsPanel
                            enabled={pointsEnabled}
                            input={pointsInput}
                            appliedPoints={pointsUsed}
                            availablePoints={availablePoints}
                            pendingPoints={pendingPoints}
                            maxPoints={userMaxPoints}
                            loading={pointsLoading}
                            loadError={pointsLoadError}
                            validationError={pointsValidationError}
                            message={pointsMessage}
                            disabled={isProcessing}
                            onToggle={setPointsEnabled}
                            onInputChange={handlePointsInputChange}
                            onApply={() => void applyPoints()}
                            onSelectSuggested={selectSuggestedPoints}
                            onSelectMaximum={selectMaximumPoints}
                            onClear={clearPoints}
                        />

                        <div className={styles.calcRow} style={{ marginTop: '20px' }}>
                            <span>Tạm tính tiền sách:</span>
                            <strong>{subTotal.toLocaleString('vi-VN')} đ</strong>
                        </div>
                        <div className={styles.calcRow}>
                            <span>Phí vận chuyển:</span>
                            <strong>{shippingFee.toLocaleString('vi-VN')} đ</strong>
                        </div>
                        {discountVal > 0 && (
                            <div className={styles.calcRow} style={{ color: '#15803d' }}>
                                <span>Giảm giá (F-Points):</span>
                                <strong>- {discountVal.toLocaleString('vi-VN')} đ</strong>
                            </div>
                        )}
                        <div className={`${styles.calcRow} ${styles.total}`}>
                            <span>Tổng cộng:</span>
                            <span className={styles.totalPriceVal}>{finalTotal.toLocaleString('vi-VN')} đ</span>
                        </div>

                        <div
                            style={{
                                marginTop: '14px',
                                padding: '10px 12px',
                                backgroundColor: '#fffbeb',
                                border: '1px solid #fde68a',
                                borderRadius: '8px',
                                fontSize: '12.5px',
                                color: '#92400e',
                                lineHeight: '1.5',
                            }}
                        >
                            <strong>Lưu ý khi thanh toán:</strong> Các sản phẩm <strong>Thuê đọc</strong> và <strong>Mua E-Book</strong> sẽ <strong>không thể hoàn tiền</strong> sau khi thanh toán thành công.
                        </div>

                        <button
                            type="button"
                            className={styles.btnCompleteOrder}
                            onClick={() => {
                                if (hasPhysicalItem && !isLoadingAddresses && addresses.length === 0) {
                                    setMissingAddressModalDismissed(false);
                                    return;
                                }
                                void submitCheckout();
                            }}
                            disabled={isProcessing || (hasPhysicalItem && isLoadingAddresses)}
                        >
                            {isProcessing ? 'Đang xử lý...' : 'Đặt mua đơn hàng ngay'}
                        </button>
                    </section>
                </div>
            </main>

            {hasPhysicalItem && !isLoadingAddresses && addresses.length === 0 && !missingAddressModalDismissed && (
                <div
                    role="presentation"
                    style={{
                        position: 'fixed',
                        inset: 0,
                        backgroundColor: 'rgba(7, 18, 51, 0.5)',
                        backdropFilter: 'blur(2px)',
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'center',
                        padding: '16px',
                        zIndex: 9999,
                    }}
                    onClick={() => setMissingAddressModalDismissed(true)}
                >
                    <div
                        role="dialog"
                        aria-modal="true"
                        onClick={(e) => e.stopPropagation()}
                        style={{
                            width: '100%',
                            maxWidth: '420px',
                            backgroundColor: '#ffffff',
                            borderRadius: '12px',
                            border: '1px solid #dbe4f3',
                            boxShadow: '0 20px 50px rgba(7, 18, 51, 0.25)',
                            overflow: 'hidden',
                        }}
                    >
                        <div style={{ padding: '16px 20px', borderBottom: '1px solid #e2e8f0', backgroundColor: '#f8fafc' }}>
                            <h3 style={{ margin: 0, fontSize: '16px', fontWeight: 700, color: '#0f172a' }}>
                                Chưa có địa chỉ nhận hàng
                            </h3>
                        </div>
                        <div style={{ padding: '18px 20px', fontSize: '14px', color: '#334155', lineHeight: 1.55 }}>
                            Bạn chưa có địa chỉ nhận hàng. Xin hãy cập nhật địa chỉ trong hồ sơ cá nhân trước khi thanh toán.
                        </div>
                        <div style={{ padding: '12px 20px', display: 'flex', justifyContent: 'flex-end', gap: '10px', borderTop: '1px solid #e2e8f0', backgroundColor: '#fafcff' }}>
                            <button
                                type="button"
                                onClick={() => setMissingAddressModalDismissed(true)}
                                style={{
                                    padding: '8px 16px',
                                    borderRadius: '6px',
                                    border: '1px solid #cbd5e1',
                                    backgroundColor: '#ffffff',
                                    color: '#475569',
                                    fontWeight: 600,
                                    cursor: 'pointer',
                                }}
                            >
                                Đóng
                            </button>
                            <button
                                type="button"
                                onClick={() => navigate('/profile')}
                                style={{
                                    padding: '8px 18px',
                                    borderRadius: '6px',
                                    border: 'none',
                                    backgroundColor: '#0B409C',
                                    color: '#ffffff',
                                    fontWeight: 600,
                                    cursor: 'pointer',
                                }}
                            >
                                OK
                            </button>
                        </div>
                    </div>
                </div>
            )}

            {isSuccessModalOpen && (
                <div className={styles.successModalOverlay} style={{ display: 'flex' }}>
                    <div className={styles.successModalBox}>
                        <h3>Đặt hàng thành công!</h3>
                        <p>Mã đơn hàng của bạn là <strong style={{ color: '#0B409C' }}>#{orderCode}</strong>.</p>
                        <button className={styles.btnCloseSuccess} onClick={() => { setIsSuccessModalOpen(false); navigate('/'); }}>
                            Quay lại trang chủ
                        </button>
                    </div>
                </div>
            )}
        </div>
    );
};

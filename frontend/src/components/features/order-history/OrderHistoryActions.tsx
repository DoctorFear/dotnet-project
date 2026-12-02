import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import type { Order, OrderItem } from '../../../types/order';
import { OrderStatus } from '../../../types/order';
import { useOrderActionForm } from '../../../hooks/useOrderActionForm';
import { bookIdOf, canCancelOrder, canConfirmReceiptOrder, canReturnOrder, canReviewOrder, purchaseLink, purchaseType, withinReturnWindow } from '../../../utils/orderHistory';
import { useWorkflow } from '../../../context/WorkflowContext';
import { useUser } from '../../../context/UserContext';
import { notifyOrderHistoryChanged } from '../../../services/orderHistoryService';
import { showAlertModal } from '../../common/AlertModal';
import OrderActionFields from './OrderActionFields';
import styles from './OrderHistoryInteractions.module.css';

export default function OrderHistoryActions({ order, item, detailPath, returnPath, allowReview = true }: { order: Order; item?: OrderItem; detailPath?: string; returnPath?: string; allowReview?: boolean }) {
    const form = useOrderActionForm(order, item);
    const navigate = useNavigate();
    const { api } = useWorkflow();
    const { updateUser } = useUser();
    const [confirmingReceipt, setConfirmingReceipt] = useState(false);
    const [confirmReceiptOpen, setConfirmReceiptOpen] = useState(false);

    const handleConfirmReceipt = async () => {
        if (confirmingReceipt) return;
        setConfirmingReceipt(true);
        try {
            await api.confirmReceipt(order.id);
            const balance = await api.balance().catch(() => null);
            if (balance) updateUser({ fPoints: balance.currentPoints });
            setConfirmReceiptOpen(false);
            notifyOrderHistoryChanged();
        } catch (err) {
            showAlertModal(err instanceof Error ? err.message : 'Không thể xác nhận đã nhận hàng.', 'Lỗi xác nhận');
        } finally {
            setConfirmingReceipt(false);
        }
    };

    const reviewed = (entry: OrderItem) => order.reviews?.some(value => value.itemId ? value.itemId === entry.id : value.bookId === bookIdOf(entry));
    const needsReview = item ? !reviewed(item) : order.orderItems.some(entry => !reviewed(entry));
    const hasPhysicalInOrder = order.orderItems.some(entry => purchaseType(entry) === 'physical');
    const hasGiftedEbook = hasPhysicalInOrder && order.orderItems.some(entry => purchaseType(entry) === 'ebook' && entry.unitPrice === 0);
    const isGiftedEbookPendingConfirm = Boolean(item && purchaseType(item) === 'ebook' && item.unitPrice === 0 && hasPhysicalInOrder && !order.receiptConfirmedAt);
    return <>
        <div className={styles.actions}>
            {!item && detailPath && <button type="button" className={styles.secondary} onClick={() => navigate(detailPath, { state: { returnPath } })}>Xem chi tiết</button>}
            {!item && canConfirmReceiptOrder(order) && (
                <button type="button" className={styles.primary} disabled={confirmingReceipt} onClick={() => setConfirmReceiptOpen(true)}>
                    {confirmingReceipt ? 'Đang xác nhận...' : 'Xác nhận đã nhận hàng'}
                </button>
            )}
            {!item && canCancelOrder(order) && <button type="button" className={styles.danger} onClick={() => form.open('cancel')}>Hủy đơn</button>}
            {allowReview && canReviewOrder(order) && needsReview && <button type="button" className={styles.primary} onClick={() => form.open('review')}>Đánh giá</button>}
            {!item && canReturnOrder(order) && withinReturnWindow(order) && <button type="button" className={styles.danger} onClick={() => form.open('return')}>Hoàn hàng</button>}
            {item && !isGiftedEbookPendingConfirm && ([OrderStatus.Confirmed, OrderStatus.Prepared, OrderStatus.Shipping, OrderStatus.Completed].includes(order.status) || (order.isPaid && [OrderStatus.Failed, OrderStatus.ReturnRequested, OrderStatus.ReturnApproved, OrderStatus.Returned].includes(order.status))) && (purchaseType(item) === 'ebook' || purchaseType(item) === 'rental') && bookIdOf(item) > 0 && <button type="button" className={styles.primary} onClick={() => navigate(`/reader/${bookIdOf(item)}`)}>Đọc sách ngay</button>}
            {item && order.status === OrderStatus.Completed && purchaseType(item) !== 'ebook' && bookIdOf(item) > 0 && <button type="button" className={styles.secondary} onClick={() => navigate(purchaseLink(item))}>{purchaseType(item) === 'rental' ? 'Gia hạn' : 'Mua lại'}</button>}
        </div>
        {confirmReceiptOpen && (
            <div
                role="presentation"
                onClick={() => !confirmingReceipt && setConfirmReceiptOpen(false)}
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
            >
                <div
                    role="dialog"
                    aria-modal="true"
                    onClick={(e) => e.stopPropagation()}
                    style={{
                        width: '100%',
                        maxWidth: '440px',
                        backgroundColor: '#ffffff',
                        borderRadius: '12px',
                        border: '1px solid #dbe4f3',
                        boxShadow: '0 20px 50px rgba(7, 18, 51, 0.25)',
                        overflow: 'hidden',
                    }}
                >
                    <div style={{ padding: '16px 20px', borderBottom: '1px solid #e2e8f0', backgroundColor: '#f8fafc' }}>
                        <h3 style={{ margin: 0, fontSize: '16px', fontWeight: 700, color: '#0f172a' }}>
                            Xác nhận đã nhận hàng #{order.id}
                        </h3>
                    </div>
                    <div style={{ padding: '18px 20px', fontSize: '14px', color: '#334155', lineHeight: 1.55 }}>
                        {hasGiftedEbook
                            ? 'Xác nhận bạn đã nhận được hàng? Sau khi xác nhận, E-Book tặng kèm sẽ được giao vào Thư viện của bạn, điểm F-Point sẽ được cộng vào ví, bạn có thể đánh giá sản phẩm và không thể yêu cầu hoàn trả hàng nữa.'
                            : 'Xác nhận bạn đã nhận được hàng? Sau khi xác nhận, điểm F-Point sẽ được cộng vào ví, bạn có thể đánh giá sản phẩm và không thể yêu cầu hoàn trả hàng nữa.'}
                    </div>
                    <div style={{ padding: '12px 20px', display: 'flex', justifyContent: 'flex-end', gap: '10px', borderTop: '1px solid #e2e8f0', backgroundColor: '#fafcff' }}>
                        <button type="button" className={styles.secondary} disabled={confirmingReceipt} onClick={() => setConfirmReceiptOpen(false)}>
                            Hủy
                        </button>
                        <button type="button" className={styles.primary} disabled={confirmingReceipt} onClick={handleConfirmReceipt}>
                            {confirmingReceipt ? 'Đang xác nhận...' : 'Xác nhận'}
                        </button>
                    </div>
                </div>
            </div>
        )}
        {form.mode && <OrderActionFields order={order} form={form} />}
    </>;
}

export function OrderHistoryNotes({ order }: { order: Order }) {
    return <div className={styles.notes}>
        {order.status === OrderStatus.Failed && <div className={styles.failure}><strong>Đơn hàng không thành công</strong><p>{order.failureReason ?? 'Đơn hàng không thực hiện thành công.'}</p></div>}
        {order.returnInfo?.outcome && <div className={order.returnInfo.outcome === 'rejected' ? styles.failure : styles.noticeWarning}><strong>{order.returnInfo.outcome === 'rejected' ? 'Yêu cầu hoàn hàng đã bị từ chối' : 'Hoàn trả không thực hiện được'}</strong>{order.returnInfo.outcomeReason && <p>{order.returnInfo.outcomeReason}</p>}</div>}
        {order.status === OrderStatus.Shipping && <div className={styles.noticeInfo}><strong>Shipper đang giao hàng cho bạn</strong><p>{order.paymentMethod === 'COD' && !order.isPaid ? `Vui lòng chuẩn bị ${order.finalAmount.toLocaleString('vi-VN')} đ tiền mặt khi nhận hàng.` : 'Vui lòng giữ liên lạc để nhận hàng từ shipper.'}</p></div>}
        {order.status === OrderStatus.ReturnRequested && <div className={styles.noticeWarning}><strong>Yêu cầu đang chờ nhân viên xét duyệt</strong><p>Bạn sẽ nhận thông báo khi có kết quả.</p></div>}
        {order.status === OrderStatus.ReturnApproved && <div className={styles.noticeInfo}><strong>Yêu cầu đã được duyệt</strong><p>Shipper sẽ đến lấy lại hàng, vui lòng giữ sách nguyên trạng.</p></div>}
        {order.status === OrderStatus.Returned && <div className={styles.noticeReturned}><strong>Hoàn trả thành công</strong><p>Đơn hàng đã được hoàn trả.</p></div>}
        {order.returnInfo && <section className={styles.evidence}><strong>Lý do &amp; bằng chứng hoàn hàng</strong><p>{order.returnInfo.reason}: {order.returnInfo.description}</p><div className={styles.attachments}>{order.returnInfo.imageUrls.map((image, index) => <a key={index} href={image} target="_blank" rel="noreferrer"><img src={image} alt={`Ảnh tình trạng sách ${index + 1}`} /></a>)}</div>{order.returnInfo.videoUrl && <video controls src={order.returnInfo.videoUrl} className={styles.video} />}</section>}
        {order.reviews?.some(review => review.isHidden || order.status === OrderStatus.Returned) && <div className={styles.hiddenReview}><strong>Đánh giá đã bị ẩn</strong><p>Đánh giá của đơn này không còn hiển thị do đơn hoàn trả.</p></div>}
    </div>;
}

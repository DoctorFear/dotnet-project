import { useEffect, useRef, useState } from 'react';
import { AlertTriangle, CheckCircle2, PackageCheck, Printer, X } from 'lucide-react';
import type { PackingDetail } from '../../../types/workflow';
import styles from './PackingConfirmationDialog.module.css';

interface PackingConfirmationDialogProps {
    open: boolean;
    detail: PackingDetail;
    busy: boolean;
    onCancel: () => void;
    onConfirm: () => void;
}

export default function PackingConfirmationDialog({
    open,
    detail,
    busy,
    onCancel,
    onConfirm,
}: PackingConfirmationDialogProps) {
    const dialogRef = useRef<HTMLDialogElement>(null);
    const [offset, setOffset] = useState({ x: 0, y: 0 });
    const [dragging, setDragging] = useState(false);

    useEffect(() => {
        const dialog = dialogRef.current;
        if (!dialog) return;
        if (open && !dialog.open) {
            dialog.showModal();
        } else if (!open && dialog.open) {
            dialog.close();
        }
    }, [open]);

    if (!open) return null;
    const quantity = detail.items.reduce((sum, item) => sum + item.quantity, 0);

    const startDrag = (event: React.MouseEvent<HTMLElement>) => {
        if ((event.target as HTMLElement).closest('button')) return;
        event.preventDefault();
        const startX = event.clientX - offset.x;
        const startY = event.clientY - offset.y;
        setDragging(true);

        const onMove = (moveEvent: MouseEvent) => {
            setOffset({ x: moveEvent.clientX - startX, y: moveEvent.clientY - startY });
        };
        const onUp = () => {
            setDragging(false);
            window.removeEventListener('mousemove', onMove);
            window.removeEventListener('mouseup', onUp);
        };
        window.addEventListener('mousemove', onMove);
        window.addEventListener('mouseup', onUp);
    };

    return (
        <dialog
            ref={dialogRef}
            className={styles.dialog}
            style={{ transform: `translate(${offset.x}px, ${offset.y}px)` }}
            role="alertdialog"
            aria-modal="true"
            aria-labelledby="packing-confirm-title"
            onCancel={(event) => {
                event.preventDefault();
                if (!busy) onCancel();
            }}
            onClick={(event) => {
                if (event.target === dialogRef.current && !busy) onCancel();
            }}
        >
                <header
                    onMouseDown={startDrag}
                    style={{ cursor: dragging ? 'grabbing' : 'grab', userSelect: 'none' }}
                    title="Kéo để di chuyển hộp thoại"
                >
                    <span><PackageCheck size={20} /></span>
                    <div>
                        <strong id="packing-confirm-title">Xác nhận hoàn tất đóng gói</strong>
                        <small>{detail.orderCode || `ORD-${String(detail.orderId).padStart(8, '0')}`}</small>
                    </div>
                    <button type="button" aria-label="Đóng" disabled={busy} onClick={onCancel}><X size={18} /></button>
                </header>
                <div className={styles.body}>
                    <div className={styles.verified}>
                        <CheckCircle2 size={18} />
                        <span>
                            <strong>Đã xác minh đủ {quantity} cuốn</strong>
                            <small>Tất cả mã sách và kiểm tra ngoại quan đã hoàn tất.</small>
                        </span>
                    </div>
                    <dl>
                        <div><dt>Người nhận</dt><dd>{detail.customerName}</dd></div>
                        <div><dt>Vận chuyển</dt><dd>{detail.shippingCarrier || 'AncientBook Delivery'}</dd></div>
                        <div><dt>Ưu tiên</dt><dd>{detail.deliveryPriority === 'Express' ? 'Hỏa tốc' : 'Đơn thường'}</dd></div>
                        <div><dt>Giao đến</dt><dd>{detail.shippingAddress}</dd></div>
                    </dl>
                    <p className={styles.warning}>
                        <AlertTriangle size={15} />
                        Sau khi xác nhận, đơn chuyển sang “Đã chuẩn bị”, sẵn sàng phân công Shipper và phiếu giao hàng sẽ được tạo.
                    </p>
                </div>
                <footer>
                    <button type="button" className={styles.cancel} disabled={busy} onClick={onCancel}>Quay lại kiểm tra</button>
                    <button type="button" className={styles.confirm} disabled={busy} onClick={onConfirm}>
                        <Printer size={15} /> {busy ? 'Đang xác nhận...' : 'Xác nhận & tạo phiếu giao hàng'}
                    </button>
                </footer>
        </dialog>
    );
}

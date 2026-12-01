import { AlertTriangle, PackageCheck, PackageX } from 'lucide-react';
import type { BookData } from '../../types/book';
import styles from './StockAvailabilityBadge.module.css';

export default function StockAvailabilityBadge({
    book,
    isOutOfStockAll = false,
}: {
    book: Pick<BookData, 'isPhysicalAvailable' | 'stockCount' | 'stockStatus'>;
    isOutOfStockAll?: boolean;
}) {
    if (isOutOfStockAll) return <span className={`${styles.badge} ${styles.empty}`}><PackageX size={13} />Hết hàng</span>;
    if (!book.isPhysicalAvailable || book.stockCount <= 0) return null;
    if (book.stockStatus === 'low_stock') return <span className={`${styles.badge} ${styles.warning}`}><AlertTriangle size={13} />Chỉ còn {book.stockCount} cuốn</span>;
    return <span className={`${styles.badge} ${styles.available}`}><PackageCheck size={13} />Còn hàng</span>;
}

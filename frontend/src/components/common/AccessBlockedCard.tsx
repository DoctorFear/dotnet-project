import React from 'react';
import { Lock } from 'lucide-react';
import styles from './AccessBlockedCard.module.css';

interface AccessBlockedAction {
    label: string;
    onClick: () => void;
}

interface AccessBlockedCardProps {
    title: string;
    message: React.ReactNode;
    badgeText?: string;
    icon?: React.ReactNode;
    primaryAction?: AccessBlockedAction;
    secondaryAction?: AccessBlockedAction;
    compact?: boolean;
}

// Thẻ hiển thị trạng thái chặn truy cập / lỗi phân quyền đồng nhất theo tông Xanh Navy
export const AccessBlockedCard: React.FC<AccessBlockedCardProps> = ({
    title,
    message,
    badgeText,
    icon,
    primaryAction,
    secondaryAction,
    compact = false,
}) => {
    return (
        <div
            role="alert"
            className={`${styles.card} ${compact ? styles.compact : ''}`}
        >
            <div className={styles.iconBox}>
                {icon ?? <Lock size={24} />}
            </div>

            {badgeText && <span className={styles.badgePill}>{badgeText}</span>}

            <h1 className={styles.title}>{title}</h1>
            <div className={styles.message}>{message}</div>

            {(primaryAction || secondaryAction) && (
                <div className={styles.actions}>
                    {primaryAction && (
                        <button
                            type="button"
                            className={styles.primaryBtn}
                            onClick={primaryAction.onClick}
                        >
                            {primaryAction.label}
                        </button>
                    )}
                    {secondaryAction && (
                        <button
                            type="button"
                            className={styles.secondaryBtn}
                            onClick={secondaryAction.onClick}
                        >
                            {secondaryAction.label}
                        </button>
                    )}
                </div>
            )}
        </div>
    );
};

export default AccessBlockedCard;

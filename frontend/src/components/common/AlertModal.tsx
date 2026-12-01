import React, { useEffect, useState } from 'react';
import { AlertCircle, X } from 'lucide-react';

interface AlertModalPayload {
    title: string;
    message: string;
}

const ALERT_MODAL_EVENT = 'app:alert-modal';

export const showAlertModal = (message: string, title = 'Thông báo') => {
    window.dispatchEvent(
        new CustomEvent<AlertModalPayload>(ALERT_MODAL_EVENT, {
            detail: { title, message },
        })
    );
};

export const AlertModalHost: React.FC = () => {
    const [queue, setQueue] = useState<AlertModalPayload[]>([]);

    useEffect(() => {
        const handler = (event: Event) => {
            const custom = event as CustomEvent<AlertModalPayload>;
            if (custom.detail?.message) {
                setQueue((prev) => [...prev, custom.detail]);
            }
        };
        window.addEventListener(ALERT_MODAL_EVENT, handler);
        return () => window.removeEventListener(ALERT_MODAL_EVENT, handler);
    }, []);

    const current = queue[0];
    if (!current) return null;

    const close = () => setQueue((prev) => prev.slice(1));

    return (
        <div
            role="presentation"
            onClick={close}
            style={{
                position: 'fixed',
                inset: 0,
                backgroundColor: 'rgba(7, 18, 51, 0.5)',
                backdropFilter: 'blur(2px)',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                padding: '16px',
                zIndex: 10000,
            }}
        >
            <div
                role="alertdialog"
                aria-modal="true"
                aria-labelledby="app-alert-modal-title"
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
                <div
                    style={{
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        gap: '10px',
                        padding: '16px 20px',
                        borderBottom: '1px solid #e2e8f0',
                        backgroundColor: '#f8fafc',
                    }}
                >
                    <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: '#0f172a' }}>
                        <AlertCircle size={18} color="#1e3a8a" />
                        <h3 id="app-alert-modal-title" style={{ margin: 0, fontSize: '16px', fontWeight: 700 }}>
                            {current.title}
                        </h3>
                    </div>
                    <button
                        type="button"
                        aria-label="Đóng"
                        onClick={close}
                        style={{
                            border: 'none',
                            background: 'transparent',
                            color: '#64748b',
                            cursor: 'pointer',
                            padding: '4px',
                            display: 'flex',
                        }}
                    >
                        <X size={18} />
                    </button>
                </div>
                <div style={{ padding: '20px', fontSize: '14px', color: '#334155', lineHeight: 1.55 }}>
                    {current.message}
                </div>
                <div
                    style={{
                        padding: '12px 20px',
                        display: 'flex',
                        justifyContent: 'flex-end',
                        borderTop: '1px solid #e2e8f0',
                        backgroundColor: '#fafcff',
                    }}
                >
                    <button
                        type="button"
                        onClick={close}
                        style={{
                            padding: '8px 20px',
                            borderRadius: '8px',
                            border: 'none',
                            backgroundColor: '#1e3a8a',
                            color: '#ffffff',
                            fontWeight: 600,
                            fontSize: '14px',
                            cursor: 'pointer',
                        }}
                    >
                        Đóng
                    </button>
                </div>
            </div>
        </div>
    );
};

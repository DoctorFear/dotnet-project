import { useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { AlertCircle, BookOpen, ChevronRight, Move, X } from 'lucide-react';
import TopBar from '../../layout/TopBar';
import Header from '../../layout/Header';
import Navbar from '../../layout/Navbar';
import styles from './Workflow.module.css';

interface WorkflowErrorProps {
    message: string;
    retry?: () => void;
}

export function WorkflowError({ message, retry }: WorkflowErrorProps) {
    return (
        <div role="alert" className={styles.error}>
            <AlertCircle size={18} />
            <span>{message}</span>
            {retry && (
                <button type="button" onClick={retry}>
                    Thử lại
                </button>
            )}
        </div>
    );
}

interface EmptyStateProps {
    title: string;
    detail?: string;
}

export function EmptyState({ title, detail }: EmptyStateProps) {
    return (
        <div className={styles.empty}>
            <BookOpen size={34} />
            <h3>{title}</h3>
            {detail && <p>{detail}</p>}
        </div>
    );
}

interface WorkflowModalProps {
    title: string;
    children: ReactNode;
    onClose: () => void;
    busy?: boolean;
    sheet?: boolean;
    wide?: boolean;
    draggable?: boolean;
}

export function WorkflowModal({
    title,
    children,
    onClose,
    busy = false,
    sheet = false,
    wide = false,
    draggable = false,
}: WorkflowModalProps) {
    const ref = useRef<HTMLDialogElement>(null);
    const [offset, setOffset] = useState({ x: 0, y: 0 });
    const [dragging, setDragging] = useState(false);

    useEffect(() => {
        const dialog = ref.current;
        dialog?.showModal();
        return () => dialog?.close();
    }, []);

    const startDrag = (event: React.MouseEvent<HTMLDivElement>) => {
        if (!draggable || (event.target as HTMLElement).closest('button')) return;
        event.preventDefault();
        const startX = event.clientX - offset.x;
        const startY = event.clientY - offset.y;
        setDragging(true);

        const onMove = (moveEvent: MouseEvent) => {
            setOffset({
                x: moveEvent.clientX - startX,
                y: moveEvent.clientY - startY,
            });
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
            ref={ref}
            className={`${styles.dialog} ${sheet ? styles.sheet : ''} ${wide ? styles.wideDialog : ''}`}
            style={draggable ? { transform: `translate(${offset.x}px, ${offset.y}px)` } : undefined}
            aria-label={title}
            onCancel={(event) => {
                event.preventDefault();
                if (!busy) onClose();
            }}
        >
            <div
                className={styles.dialogHeading}
                onMouseDown={startDrag}
                style={draggable ? { cursor: dragging ? 'grabbing' : 'grab', userSelect: 'none' } : undefined}
                title={draggable ? 'Kéo để di chuyển hộp thoại' : undefined}
            >
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                    {draggable && <Move size={16} color="#64748b" aria-hidden="true" />}
                    <h2>{title}</h2>
                </div>
                <button
                    type="button"
                    aria-label="Đóng"
                    disabled={busy}
                    onClick={onClose}
                >
                    <X size={21} />
                </button>
            </div>
            {children}
        </dialog>
    );
}

interface MemberShellProps {
    title: string;
    subtitle: string;
    children: ReactNode;
}

export function MemberShell({ title, subtitle, children }: MemberShellProps) {
    return (
        <>
            <TopBar />
            <Header />
            <Navbar />
            <main className={styles.memberContainer}>
                <div className={styles.breadcrumb}>
                    <Link to="/">Trang chủ</Link>
                    <ChevronRight size={13} />
                    <span>Tài khoản của tôi</span>
                    <ChevronRight size={13} />
                    <span>{title}</span>
                </div>
                <section className={styles.memberMain}>
                    <div className={styles.pageHeading}>
                        <h1>{title}</h1>
                        <p>{subtitle}</p>
                    </div>
                    {children}
                </section>
            </main>
        </>
    );
}

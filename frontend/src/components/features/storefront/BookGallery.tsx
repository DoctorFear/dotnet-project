import { useCallback, useEffect, useRef, useState } from 'react';
import { ChevronLeft, ChevronRight, RotateCcw, X, ZoomIn, ZoomOut } from 'lucide-react';
import styles from './BookGallery.module.css';
import BookCover from '../../common/BookCover';

const MIN_ZOOM = 1;
const MAX_ZOOM = 4;
const ZOOM_STEP = 0.25;

// Giới hạn hệ số phóng to ảnh trong khoảng hợp lệ
const clampZoom = (value: number) => Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, Number(value.toFixed(2))));

export default function BookGallery({ title, images }: { title: string; images: string[] }) {
    const [selected, setSelected] = useState('');
    const [zoom, setZoom] = useState(false);
    const [isHovering, setIsHovering] = useState(false);
    const [hoverPos, setHoverPos] = useState({ x: 50, y: 50 });
    const image = images.includes(selected) ? selected : images[0];

    // Tính tọa độ kính lúp (%) theo vị trí con trỏ chuột trên ảnh chính
    const handleMouseMove = (event: React.MouseEvent<HTMLButtonElement>) => {
        const rect = event.currentTarget.getBoundingClientRect();
        if (rect.width <= 0 || rect.height <= 0) return;
        const x = Math.min(100, Math.max(0, ((event.clientX - rect.left) / rect.width) * 100));
        const y = Math.min(100, Math.max(0, ((event.clientY - rect.top) / rect.height) * 100));
        setHoverPos({ x, y });
    };

    return (
        <div>
            <button
                type="button"
                className={styles.main}
                onClick={() => setZoom(true)}
                onMouseEnter={() => image && setIsHovering(true)}
                onMouseMove={handleMouseMove}
                onMouseLeave={() => setIsHovering(false)}
                title="Rê chuột để soi ảnh, nhấp để mở phóng to"
                aria-label="Phóng to ảnh sách"
                disabled={!image}
            >
                <span className={styles.mainViewport}>
                    <span
                        className={styles.mainViewport}
                        style={{
                            transformOrigin: `${hoverPos.x}% ${hoverPos.y}%`,
                            transform: isHovering && image ? 'scale(2)' : 'scale(1)',
                            transition: 'transform 0.12s ease-out',
                        }}
                    >
                        <BookCover src={image} title={title} />
                    </span>
                </span>
                <ZoomIn className={styles.zoomIcon} size={20} />
            </button>
            <div className={styles.thumbnails}>
                {images.map((url, index) => (
                    <button
                        type="button"
                        key={url}
                        aria-label={`Ảnh ${index + 1}`}
                        aria-pressed={url === image}
                        onClick={() => setSelected(url)}
                    >
                        <BookCover src={url} title={`${title} - ảnh ${index + 1}`} />
                    </button>
                ))}
            </div>
            {zoom && (
                <BookImagePreview
                    images={images}
                    src={image}
                    title={title}
                    onSelect={setSelected}
                    onClose={() => setZoom(false)}
                />
            )}
        </div>
    );
}

// Hộp thoại xem ảnh phóng to tương tác (cuộn zoom, kéo di chuyển, đổi ảnh)
function BookImagePreview({
    images,
    src,
    title,
    onSelect,
    onClose,
}: {
    images: string[];
    src?: string;
    title: string;
    onSelect: (url: string) => void;
    onClose: () => void;
}) {
    const ref = useRef<HTMLDialogElement>(null);
    const [scale, setScale] = useState(1);
    const [offset, setOffset] = useState({ x: 0, y: 0 });
    const [isDragging, setIsDragging] = useState(false);
    const dragRef = useRef({ active: false, startX: 0, startY: 0, originX: 0, originY: 0 });

    const currentIndex = src ? images.indexOf(src) : -1;

    const resetTransform = useCallback(() => {
        setScale(1);
        setOffset({ x: 0, y: 0 });
    }, []);

    const updateScale = useCallback((nextValue: number) => {
        const clamped = clampZoom(nextValue);
        setScale(clamped);
        if (clamped <= 1) {
            setOffset({ x: 0, y: 0 });
        }
    }, []);

    const switchImage = useCallback((step: number) => {
        if (images.length <= 1 || currentIndex < 0) return;
        const nextIndex = (currentIndex + step + images.length) % images.length;
        resetTransform();
        onSelect(images[nextIndex]);
    }, [images, currentIndex, onSelect, resetTransform]);

    useEffect(() => {
        const dialog = ref.current;
        dialog?.showModal();
        return () => dialog?.close();
    }, []);

    useEffect(() => {
        const handleKeyDown = (event: KeyboardEvent) => {
            if (event.key === '+' || event.key === '=') {
                event.preventDefault();
                updateScale(scale + ZOOM_STEP);
            } else if (event.key === '-') {
                event.preventDefault();
                updateScale(scale - ZOOM_STEP);
            } else if (event.key === '0') {
                event.preventDefault();
                resetTransform();
            } else if (event.key === 'ArrowLeft') {
                event.preventDefault();
                switchImage(-1);
            } else if (event.key === 'ArrowRight') {
                event.preventDefault();
                switchImage(1);
            }
        };
        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [scale, updateScale, resetTransform, switchImage]);

    const handleWheel = (event: React.WheelEvent<HTMLDivElement>) => {
        event.preventDefault();
        const delta = event.deltaY < 0 ? ZOOM_STEP : -ZOOM_STEP;
        updateScale(scale + delta);
    };

    const handlePointerDown = (event: React.PointerEvent<HTMLDivElement>) => {
        if (scale <= 1) return;
        event.preventDefault();
        event.currentTarget.setPointerCapture(event.pointerId);
        dragRef.current = {
            active: true,
            startX: event.clientX,
            startY: event.clientY,
            originX: offset.x,
            originY: offset.y,
        };
        setIsDragging(true);
    };

    const handlePointerMove = (event: React.PointerEvent<HTMLDivElement>) => {
        if (!dragRef.current.active) return;
        setOffset({
            x: dragRef.current.originX + (event.clientX - dragRef.current.startX),
            y: dragRef.current.originY + (event.clientY - dragRef.current.startY),
        });
    };

    const handlePointerUp = () => {
        if (!dragRef.current.active) return;
        dragRef.current.active = false;
        setIsDragging(false);
    };

    return (
        <dialog
            ref={ref}
            className={styles.zoom}
            aria-label={title}
            onCancel={(event) => {
                event.preventDefault();
                onClose();
            }}
        >
            <div className={styles.zoomToolbar}>
                <button
                    type="button"
                    title="Thu nhỏ (-)"
                    aria-label="Thu nhỏ ảnh"
                    disabled={scale <= MIN_ZOOM}
                    onClick={() => updateScale(scale - ZOOM_STEP)}
                >
                    <ZoomOut size={18} />
                </button>
                <span className={styles.zoomPercent}>{Math.round(scale * 100)}%</span>
                <button
                    type="button"
                    title="Phóng to (+)"
                    aria-label="Phóng to ảnh"
                    disabled={scale >= MAX_ZOOM}
                    onClick={() => updateScale(scale + ZOOM_STEP)}
                >
                    <ZoomIn size={18} />
                </button>
                <button
                    type="button"
                    title="Đặt lại kích thước gốc (0)"
                    aria-label="Đặt lại tỷ lệ 100%"
                    disabled={scale === 1 && offset.x === 0 && offset.y === 0}
                    onClick={resetTransform}
                >
                    <RotateCcw size={17} />
                </button>
                <button type="button" title="Đóng ảnh (ESC)" aria-label="Đóng xem ảnh" onClick={onClose}>
                    <X size={18} />
                </button>
            </div>

            {images.length > 1 && (
                <>
                    <button
                        type="button"
                        className={`${styles.zoomNavBtn} ${styles.zoomNavPrev}`}
                        title="Ảnh trước"
                        aria-label="Ảnh trước"
                        onClick={() => switchImage(-1)}
                    >
                        <ChevronLeft size={22} />
                    </button>
                    <button
                        type="button"
                        className={`${styles.zoomNavBtn} ${styles.zoomNavNext}`}
                        title="Ảnh tiếp theo"
                        aria-label="Ảnh tiếp theo"
                        onClick={() => switchImage(1)}
                    >
                        <ChevronRight size={22} />
                    </button>
                    {currentIndex >= 0 && (
                        <div className={styles.zoomCounter}>
                            {currentIndex + 1} / {images.length}
                        </div>
                    )}
                </>
            )}

            <div
                className={styles.zoomStage}
                onWheel={handleWheel}
                onPointerDown={handlePointerDown}
                onPointerMove={handlePointerMove}
                onPointerUp={handlePointerUp}
                onPointerCancel={handlePointerUp}
                onDoubleClick={() => {
                    if (scale > 1) resetTransform();
                    else updateScale(2);
                }}
                onClick={(event) => {
                    if (event.target === event.currentTarget && scale === 1) {
                        onClose();
                    }
                }}
                style={{ cursor: scale > 1 ? (isDragging ? 'grabbing' : 'grab') : 'zoom-in' }}
            >
                <div
                    className={`${styles.zoomImageWrap} ${isDragging ? styles.zoomImageWrapDragging : ''}`}
                    style={{
                        transform: `translate(${offset.x}px, ${offset.y}px) scale(${scale})`,
                    }}
                >
                    <BookCover src={src} title={title} className={styles.zoomImage} />
                </div>
            </div>
        </dialog>
    );
}

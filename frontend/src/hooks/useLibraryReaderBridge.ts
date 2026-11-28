import { useEffect, useRef, useState } from 'react';
import { useUser } from '../context/UserContext';
import {
    checkLibraryBookAccess,
    updateReadingProgress,
} from '../services/libraryService';
import type { LibraryBook } from '../types/library';
import type { ReaderEditionDto } from '../types/reader';

interface ReaderBridgeTarget {
    edition: ReaderEditionDto | null;
    loadingPages: boolean;
    pages: Array<{ pageNumber: number }>;
    leftPage: number;
    totalPages: number;
    goToPage: (target: number) => void;
}

// Xác thực quyền đọc server-side cho Member và đồng bộ tiến trình trang đọc với DB
export const useLibraryReaderBridge = (
    bookId: string | undefined,
    reader: ReaderBridgeTarget,
    initialLastReadPage?: number
) => {
    const { isLoggedIn, user } = useUser();
    const numericBookId = Number(bookId);
    const isValidNumericId = Number.isInteger(numericBookId) && numericBookId > 0;
    const isStaffOrAdmin = user?.role === 'Staff' || user?.role === 'Admin';

    const [isCheckingAccess, setIsCheckingAccess] = useState<boolean>(
        () => !isStaffOrAdmin && isValidNumericId
    );
    const [hasAccess, setHasAccess] = useState<boolean>(() => isStaffOrAdmin);
    const [blockedMessage, setBlockedMessage] = useState<string | null>(null);
    const [blockedBook, setBlockedBook] = useState<LibraryBook | null>(null);
    const [targetRestorePage, setTargetRestorePage] = useState<number>(
        initialLastReadPage ?? 1
    );
    const [restoreCompleted, setRestoreCompleted] = useState<boolean>(false);

    const restoredBookRef = useRef<number | null>(null);
    const lastSavedKeyRef = useRef<string>('');

    useEffect(() => {
        if (isStaffOrAdmin) {
            setIsCheckingAccess(false);
            setHasAccess(true);
            setBlockedMessage(null);
            setBlockedBook(null);
            setRestoreCompleted(true);
            return;
        }

        if (!isLoggedIn || !user?.id) {
            setIsCheckingAccess(false);
            setHasAccess(false);
            setBlockedMessage('Vui lòng đăng nhập bằng tài khoản thành viên để đọc sách.');
            setBlockedBook(null);
            return;
        }

        if (!isValidNumericId) {
            setIsCheckingAccess(false);
            setHasAccess(false);
            setBlockedMessage('Mã sách không hợp lệ.');
            setBlockedBook(null);
            return;
        }

        let active = true;
        setIsCheckingAccess(true);
        setBlockedMessage(null);
        setBlockedBook(null);
        setRestoreCompleted(false);
        restoredBookRef.current = null;
        lastSavedKeyRef.current = '';

        checkLibraryBookAccess(numericBookId)
            .then((access) => {
                if (!active) return;
                if (!access.hasAccess) {
                    setHasAccess(false);
                    setBlockedMessage(access.message);
                    setBlockedBook(access.book);
                } else {
                    setHasAccess(true);
                    setBlockedMessage(null);
                    setBlockedBook(access.book);
                    const serverPage = access.lastReadPage > 0
                        ? access.lastReadPage
                        : initialLastReadPage ?? 1;
                    setTargetRestorePage(serverPage);
                }
            })
            .catch((err) => {
                if (!active) return;
                setHasAccess(false);
                setBlockedMessage(
                    err instanceof Error
                        ? err.message
                        : 'Không thể xác thực quyền đọc sách từ máy chủ.'
                );
            })
            .finally(() => {
                if (active) setIsCheckingAccess(false);
            });

        return () => {
            active = false;
        };
    }, [isStaffOrAdmin, isLoggedIn, user?.id, isValidNumericId, numericBookId, initialLastReadPage]);

    // Khôi phục vị trí trang đọc gần nhất sau khi ấn bản thật tải xong trang
    useEffect(() => {
        if (
            isStaffOrAdmin ||
            !hasAccess ||
            isCheckingAccess ||
            !reader.edition ||
            reader.loadingPages ||
            reader.pages.length === 0
        ) {
            return;
        }

        if (restoredBookRef.current === numericBookId) {
            return;
        }

        restoredBookRef.current = numericBookId;

        if (targetRestorePage > 1 && targetRestorePage <= reader.totalPages) {
            const expectedPage =
                targetRestorePage % 2 === 0 ? targetRestorePage - 1 : targetRestorePage;
            lastSavedKeyRef.current = `${expectedPage}:${reader.totalPages}`;
            reader.goToPage(targetRestorePage);
        }

        setRestoreCompleted(true);
    }, [
        isStaffOrAdmin,
        hasAccess,
        isCheckingAccess,
        numericBookId,
        reader,
        targetRestorePage,
    ]);

    // Tự động lưu tiến trình trang đọc sau khi người dùng chuyển trang (debounce 800ms)
    useEffect(() => {
        if (
            isStaffOrAdmin ||
            !hasAccess ||
            !restoreCompleted ||
            !reader.edition ||
            reader.loadingPages ||
            reader.totalPages <= 0 ||
            !isValidNumericId
        ) {
            return;
        }

        const progressKey = `${reader.leftPage}:${reader.totalPages}`;
        if (lastSavedKeyRef.current === progressKey) {
            return;
        }

        const timer = window.setTimeout(() => {
            lastSavedKeyRef.current = progressKey;
            void updateReadingProgress(numericBookId, {
                lastReadPage: reader.leftPage,
                totalPages: reader.totalPages,
            }).catch(() => {
                // Bỏ qua lỗi mạng tạm thời khi tự động lưu tiến trình đọc
            });
        }, 800);

        return () => window.clearTimeout(timer);
    }, [
        isStaffOrAdmin,
        hasAccess,
        restoreCompleted,
        reader.edition,
        reader.loadingPages,
        reader.leftPage,
        reader.totalPages,
        isValidNumericId,
        numericBookId,
    ]);

    return {
        isCheckingAccess,
        blockedMessage,
        blockedBook,
    };
};

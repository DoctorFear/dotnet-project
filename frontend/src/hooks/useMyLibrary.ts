import { useCallback, useEffect, useState } from 'react';
import { useUser } from '../context/UserContext';
import { getMyLibrary } from '../services/libraryService';
import type { LibraryBook } from '../types/library';

export const useMyLibrary = () => {
    const { isLoggedIn, user } = useUser();
    const [books, setBooks] = useState<LibraryBook[]>([]);
    const [loading, setLoading] = useState<boolean>(false);
    const [error, setError] = useState<string>('');

    const load = useCallback(async () => {
        if (!isLoggedIn || !user?.id || (user.role && user.role !== 'Member')) {
            setBooks([]);
            setLoading(false);
            setError('');
            return;
        }

        setLoading(true);
        try {
            const data = await getMyLibrary();
            setBooks(data);
            setError('');
        } catch (cause) {
            setError(cause instanceof Error ? cause.message : 'Không thể tải tủ sách.');
        } finally {
            setLoading(false);
        }
    }, [isLoggedIn, user?.id, user?.role]);

    useEffect(() => {
        void load();

        const handleOrderChanged = () => {
            void load();
        };
        window.addEventListener('order-history-changed', handleOrderChanged);
        return () => {
            window.removeEventListener('order-history-changed', handleOrderChanged);
        };
    }, [load]);

    return { books, loading, error, reload: load };
};

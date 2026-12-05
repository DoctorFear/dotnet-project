import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { PasswordField } from './PasswordField';
import { isAdminOnlyDomain } from '../../../config/portal';
import type { LoginRequestDto } from '../../../types/user';
import styles from './LoginForm.module.css';

interface LoginFormProps {
    onSubmit: (payload: LoginRequestDto) => Promise<{ success: boolean; message?: string }> | void;
    isLoading: boolean;
}

export const LoginForm: React.FC<LoginFormProps> = ({ onSubmit, isLoading }) => {
    const [username, setUsername] = useState('');
    const [password, setPassword] = useState('');
    const [errors, setErrors] = useState<{ username?: string; password?: string; general?: string }>({});

    const handleSubmit = async (e: React.FormEvent) => {
        e.preventDefault();

        const trimmedUsername = username.trim();
        const trimmedPassword = password.trim();
        const newErrors: { username?: string; password?: string; general?: string } = {};

        // 1. Kiểm tra Username hoặc Email: [Required], tối đa 100 ký tự
        if (!trimmedUsername) {
            newErrors.username = 'Tên đăng nhập hoặc email không được để trống';
        } else if (trimmedUsername.length > 100) {
            newErrors.username = 'Tên đăng nhập hoặc email tối đa 100 ký tự.';
        }

        // 2. Kiểm tra Password: [Required]
        if (!password || !trimmedPassword) {
            newErrors.password = 'Mật khẩu không được để trống';
        }

        if (Object.keys(newErrors).length > 0) {
            setErrors(newErrors);
            return;
        }

        setErrors({});
        const res = await onSubmit({ username: trimmedUsername, password });
        if (res && !res.success && res.message) {
            setErrors({ general: res.message });
        }
    };

    return (
        <div className={styles.formColumn}>
            <h2 className={styles.formTitle}>Đăng nhập</h2>
            <p className={styles.formSubtitle}>Cổng đăng nhập tập trung cho toàn bộ hệ thống ancientBOOK</p>

            {errors.general && <div className={styles.alertError}>{errors.general}</div>}

            <form onSubmit={handleSubmit} className={styles.form} noValidate>
                <div className={styles.formGroup}>
                    <label className={styles.formLabel} htmlFor="loginUsername">
                        Tên đăng nhập hoặc Email
                    </label>
                    <input
                        id="loginUsername"
                        type="text"
                        className={`${styles.formInput} ${errors.username ? styles.isInvalid : ''}`}
                        placeholder="Nhập tên đăng nhập hoặc email của bạn"
                        value={username}
                        onChange={(e) => {
                            setUsername(e.target.value);
                            if (errors.username || errors.general) {
                                setErrors(prev => ({ ...prev, username: undefined, general: undefined }));
                            }
                        }}
                        maxLength={100}
                    />
                    <span className={styles.errorText}>{errors.username}</span>
                </div>

                <PasswordField
                    id="loginPassword"
                    label="Mật khẩu"
                    value={password}
                    onChange={(e) => {
                        setPassword(e.target.value);
                        if (errors.password || errors.general) {
                            setErrors(prev => ({ ...prev, password: undefined, general: undefined }));
                        }
                    }}
                    placeholder="Nhập mật khẩu của bạn"
                    error={errors.password}
                />

                <button 
                    type="submit" 
                    className={styles.btnLogin} 
                    disabled={isLoading}
                >
                    {isLoading ? 'Đang chuyển hướng...' : 'Đăng nhập'}
                </button>
            </form>

            <div className={styles.formBottomRow}>
                <Link to="/forgot-password" className={styles.forgotLink}>
                    Quên mật khẩu?
                </Link>
                {!isAdminOnlyDomain && (
                    <span className={styles.registerHint}>
                        Chưa có tài khoản độc giả?
                        <Link to="/register" className={styles.formLink}>
                            Đăng ký ngay
                        </Link>
                    </span>
                )}
            </div>
        </div>
    );
};

export default LoginForm;

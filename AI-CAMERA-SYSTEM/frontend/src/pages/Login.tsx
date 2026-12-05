import React, { useState } from 'react';
import { Eye, EyeOff, LockKeyhole, ShieldCheck, UserRound } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { message } from 'antd';
import { useAuthStore } from '../store/authStore';
import { api } from '../services/api';

const LoginPage: React.FC = () => {
  const [loading, setLoading] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [loginError, setLoginError] = useState('');
  const navigate = useNavigate();
  const setAuth = useAuthStore((state) => state.setAuth);

  const onSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const username = String(form.get('username') ?? '').trim();
    const password = String(form.get('password') ?? '');

    if (!username || !password) {
      message.error('Vui lòng nhập tên đăng nhập và mật khẩu.');
      return;
    }

    setLoading(true);
    setLoginError('');
    try {
      const response = await api.post('/auth/login', { username, password });
      const { accessToken, refreshToken, user } = response.data.data;
      setAuth(accessToken, refreshToken, user);
      message.success('Đăng nhập thành công.');
      navigate(user.role === 'Invigilator' ? '/exams' : '/');
    } catch (error: any) {
      const status = error.response?.status;
      setLoginError(status === 401 ? 'Tên đăng nhập hoặc mật khẩu không đúng.'
        : status >= 500 ? 'Máy chủ đang gặp lỗi. Vui lòng thử lại sau.'
        : !error.response ? 'Không kết nối được máy chủ. Kiểm tra kết nối và thử lại.'
        : error.response?.data?.message || 'Không thể đăng nhập. Vui lòng thử lại.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <main className="login-split-page">
      <section className="login-brand-panel">
        <div className="login-brand-content">
          <div className="login-brand-header">
            <img src="/login-logo.png" alt="AI Camera System" className="login-brand-logo" />
            <div>
              <h2>AI CAMERA SYSTEM</h2>
              <p>Smart monitoring and safety platform</p>
            </div>
          </div>

          <div className="login-brand-message">
            <span className="login-brand-kicker">AI-POWERED MONITORING</span>
            <h1>Giám sát thông minh<br />cho không gian an toàn.</h1>
            <p>Phát hiện hành vi sử dụng điện thoại theo thời gian thực với AI và camera giám sát.</p>
          </div>

          <ul className="login-feature-list">
            <li><span className="login-feature-icon"><ShieldCheck size={17} /></span><span>Phát hiện điện thoại theo thời gian thực</span></li>
            <li><span className="login-feature-icon"><LockKeyhole size={17} /></span><span>Cảnh báo nhanh và bảo mật dữ liệu</span></li>
            <li><span className="login-feature-icon"><Eye size={17} /></span><span>Theo dõi tập trung mọi camera</span></li>
          </ul>
        </div>
      </section>

      <section className="login-form-panel">
        <a className="login-help-link" href="mailto:support@example.com">(?) Cần trợ giúp?</a>
        <div className="login-form-card">
          <span className="login-form-tag">SECURE ACCESS</span>
          <h2>Đăng nhập</h2>
          <p className="login-form-description">Truy cập hệ thống giám sát AI của bạn.</p>

          <form onSubmit={onSubmit}>
            {loginError && <p role="alert" className="text-red-400">{loginError}</p>}
            <div className="login-field">
              <label htmlFor="username">Tên đăng nhập</label>
              <div className="login-input-wrap">
                <UserRound size={18} aria-hidden="true" />
                <input id="username" name="username" type="text" placeholder="Nhập tên đăng nhập" autoComplete="username" required />
              </div>
            </div>

            <div className="login-field">
              <label htmlFor="password">Mật khẩu</label>
              <div className="login-input-wrap">
                <LockKeyhole size={18} aria-hidden="true" />
                <input id="password" name="password" type={showPassword ? 'text' : 'password'} placeholder="Nhập mật khẩu" autoComplete="current-password" required />
                <button type="button" className="login-password-toggle" onClick={() => setShowPassword((visible) => !visible)} aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}>
                  {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
            </div>

            <div className="login-options">
              <label><input type="checkbox" /> Ghi nhớ đăng nhập</label>
              <button type="button" className="login-forgot">Quên mật khẩu?</button>
            </div>

            <button type="submit" className="login-submit" disabled={loading}>
              {loading ? 'Đang đăng nhập...' : 'Đăng nhập'}
              {!loading && <span aria-hidden="true">→</span>}
            </button>
          </form>
          <p className="login-footer-note">AI Camera System · Secure monitoring platform</p>
        </div>
      </section>
    </main>
  );
};

export default LoginPage;

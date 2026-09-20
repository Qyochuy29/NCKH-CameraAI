import { theme } from 'antd';
import type { ThemeConfig } from 'antd';

export const antThemeConfig: ThemeConfig = {
  algorithm: theme.defaultAlgorithm,
  token: {
    colorPrimary: '#69d2a3',
    colorInfo: '#69d2a3',
    colorSuccess: '#69d2a3',
    colorWarning: '#e2b75a',
    colorError: '#ef7e7e',
    colorBgBase: '#ffffff',
    colorBgContainer: '#ffffff',
    colorBgElevated: '#ffffff',
    colorBorder: '#e7ece9',
    colorText: '#17231e',
    colorTextSecondary: '#6f7e76',
    borderRadius: 12,
    fontFamily: "Inter, ui-sans-serif, -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif",
  },
  components: {
    Layout: {
      headerBg: '#ffffff',
      siderBg: '#ffffff',
      bodyBg: '#f7faf8',
    },
    Card: {
      colorBgContainer: '#ffffff',
      colorBorderSecondary: '#e7ece9',
    },
    Table: {
      colorBgContainer: '#ffffff',
      headerBg: '#f4f8f5',
      rowHoverBg: '#f3faf6',
      borderColor: '#e7ece9',
    },
    Menu: {
      colorBgContainer: '#ffffff',
      itemBg: '#ffffff',
      itemColor: '#6f7e76',
      itemHoverColor: '#063925',
      itemSelectedBg: '#e9f8f0',
      itemSelectedColor: '#063925',
      activeBarWidth: 0,
    }
  }
};

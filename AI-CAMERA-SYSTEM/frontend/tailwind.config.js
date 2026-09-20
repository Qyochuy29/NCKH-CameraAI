/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      colors: {
        'ai-black': '#0d0d0d',
        'ai-gray': '#141414',
        'ai-blue': '#177ddc',
        'ai-cyan': '#13c2c2',
        'ai-red': '#d32029',
        'ai-orange': '#d87a16',
        'ai-yellow': '#d89614',
      },
      backgroundImage: {
        'gradient-radial': 'radial-gradient(var(--tw-gradient-stops))',
      }
    },
  },
  // Ensure Tailwind doesn't conflict with Ant Design default resets
  corePlugins: {
    preflight: false,
  },
  plugins: [],
}

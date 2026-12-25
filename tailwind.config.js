/** The styles for the class names in the .razor files. After using a new one, run:
 *    npx tailwindcss@3.4.17 --minify -o wwwroot/tailwind.css
 *  The workflow does the same when the game is published. */
module.exports = {
    content: ['./App.razor', './{Components,Pages,Shared,Services,Model}/**/*.{razor,cs}', './wwwroot/index.html', './wwwroot/*.js'],
    theme: {
        extend: {
            fontFamily: {
                sans: ['Fredoka', 'Outfit', '-apple-system', 'BlinkMacSystemFont', 'sans-serif'],
                heading: ['Outfit', 'Fredoka', 'sans-serif'],
                fun: ['Chewy', 'cursive'],
            },
            animation: {
                'fade-in': 'fade-in 0.18s cubic-bezier(0.16, 1, 0.3, 1)',
                'scale-in': 'scale-in 0.22s cubic-bezier(0.16, 1, 0.3, 1)',
                'slide-up': 'slide-up 0.25s cubic-bezier(0.16, 1, 0.3, 1)',
                'pulse-glow': 'pulse-glow 1.5s ease-in-out infinite',
                'critical-pulse': 'critical-pulse 0.8s ease-in-out infinite',
                'orbit-spin': 'orbit-spin 2s linear infinite',
            },
        },
    },
};

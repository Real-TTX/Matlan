const themeModeKey = "matlen-theme-mode";
const root = document.documentElement;
const themeButton = document.querySelector("[data-theme-toggle]");
const menuButton = document.querySelector("[data-menu-toggle]");
const menuPanel = document.querySelector("[data-menu-panel]");
const systemThemeQuery = window.matchMedia ? window.matchMedia("(prefers-color-scheme: dark)") : null;

function getStoredThemeMode() {
    return localStorage.getItem(themeModeKey) || root.getAttribute("data-theme-mode") || "auto";
}

function resolveTheme(mode) {
    if (mode === "auto") {
        return systemThemeQuery?.matches ? "dark" : "light";
    }

    return mode;
}

function applyThemeMode(mode) {
    const resolvedTheme = resolveTheme(mode);
    root.setAttribute("data-theme-mode", mode);
    root.setAttribute("data-theme", resolvedTheme);
    localStorage.setItem(themeModeKey, mode);

    if (themeButton) {
        const modeLabel = mode === "auto" ? "Auto" : mode === "dark" ? "Dark" : "Bright";
        themeButton.setAttribute("aria-label", `Theme: ${modeLabel}`);
        themeButton.setAttribute("title", `Theme: ${modeLabel}`);
    }
}

function getNextThemeMode(mode) {
    if (mode === "auto") {
        return "dark";
    }

    if (mode === "dark") {
        return "light";
    }

    return "auto";
}

applyThemeMode(getStoredThemeMode());

function syncHeaderState() {
    root.classList.toggle("is-scrolled", window.scrollY > 24);
}

themeButton?.addEventListener("click", () => {
    applyThemeMode(getNextThemeMode(getStoredThemeMode()));
});

systemThemeQuery?.addEventListener("change", () => {
    if (getStoredThemeMode() === "auto") {
        applyThemeMode("auto");
    }
});

menuButton?.addEventListener("click", () => {
    const isOpen = menuPanel?.classList.toggle("is-open");
    menuButton.setAttribute("aria-expanded", isOpen ? "true" : "false");
    menuButton.setAttribute("aria-label", isOpen ? "Close menu" : "Open menu");
});

window.addEventListener("scroll", syncHeaderState, { passive: true });
syncHeaderState();

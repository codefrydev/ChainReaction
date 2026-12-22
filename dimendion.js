// Size of the space the board can use. Falls back to the window before the game page is drawn.
window.getInnerDimensions = () => {
    const arena = document.getElementById('arena');
    // Judged from the window: the arena has no real size until its styles are in place.
    const sidebar = window.innerWidth >= 1024 ? 340 : 0;
    return {
        Wide: window.innerWidth - sidebar > window.innerHeight - 150,
        Width: arena ? arena.clientWidth : window.innerWidth,
        Height: arena ? arena.clientHeight : window.innerHeight
    };
};

window.chainReactionLayout = {
    _observer: null,
    _timeout: null,
    register(dotNetHelper) {
        this.unregister();
        const arena = document.getElementById('arena');
        if (!arena) return;
        this._observer = new ResizeObserver(() => {
            clearTimeout(this._timeout);
            this._timeout = setTimeout(() => dotNetHelper.invokeMethodAsync('OnWindowResize'), 60);
        });
        this._observer.observe(arena);
    },
    unregister() {
        this._observer?.disconnect();
        this._observer = null;
        clearTimeout(this._timeout);
    }
};

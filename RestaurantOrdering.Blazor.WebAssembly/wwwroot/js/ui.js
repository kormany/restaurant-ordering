window.restaurantOrdering = {
    scrollToMenuEditor(input) {
        if (!input || !input.isConnected) return;

        const editor = input.closest("#menu-item-editor");
        if (!editor) return;

        input.focus({ preventScroll: true });
        editor.scrollIntoView({ behavior: "instant", block: "start" });
    }
};

mergeInto(LibraryManager.library, {
    CopyToClipboard: function (textPointer) {
        var text = UTF8ToString(textPointer);

        // The old way of copying. Needed when the page is inside another one that blocks the clipboard, like on itch.io.
        function copyWithTextArea() {
            var previous = document.activeElement;
            var textArea = document.createElement("textarea");
            textArea.value = text;
            textArea.style.position = "fixed";
            textArea.style.opacity = "0";
            document.body.appendChild(textArea);
            textArea.select();
            document.execCommand("copy");
            document.body.removeChild(textArea);
            if (previous) { previous.focus(); }
        }

        if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(text).catch(copyWithTextArea);
        } else {
            copyWithTextArea();
        }
    }
});

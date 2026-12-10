mergeInto(LibraryManager.library, {
    // Returns 1 if window.localStorage is readable and writable, otherwise 0.
    FeedMeStorage_IsAvailable: function () {
        try {
            if (typeof window === "undefined" || !window.localStorage) {
                return 0;
            }
            var testKey = "__FeedMe_StorageTest__";
            window.localStorage.setItem(testKey, "1");
            var readBack = window.localStorage.getItem(testKey);
            window.localStorage.removeItem(testKey);
            return readBack === "1" ? 1 : 0;
        } catch (e) {
            return 0;
        }
    },

    // Synchronously writes a string value to window.localStorage. Returns 1 on success, 0 on failure.
    FeedMeStorage_Save: function (keyPtr, valuePtr) {
        try {
            if (typeof window === "undefined" || !window.localStorage) {
                return 0;
            }
            var key = UTF8ToString(keyPtr);
            var value = UTF8ToString(valuePtr);
            window.localStorage.setItem(key, value);
            return 1;
        } catch (e) {
            return 0;
        }
    },

    // Synchronously reads a string value from window.localStorage. Returns empty string if missing or blocked.
    FeedMeStorage_Load: function (keyPtr) {
        var result = "";
        try {
            if (typeof window !== "undefined" && window.localStorage) {
                var key = UTF8ToString(keyPtr);
                var stored = window.localStorage.getItem(key);
                if (stored !== null && stored !== undefined) {
                    result = stored;
                }
            }
        } catch (e) {
            result = "";
        }

        var bufferSize = lengthBytesUTF8(result) + 1;
        var buffer = _malloc(bufferSize);
        stringToUTF8(result, buffer, bufferSize);
        return buffer;
    },

    // Removes a key from window.localStorage.
    FeedMeStorage_Delete: function (keyPtr) {
        try {
            if (typeof window !== "undefined" && window.localStorage) {
                var key = UTF8ToString(keyPtr);
                window.localStorage.removeItem(key);
            }
        } catch (e) {
            // Ignore storage errors in restricted browser contexts
        }
    }
});

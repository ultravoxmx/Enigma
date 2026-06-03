window.enigmaRender = function (cells) {
}
let monochromeMode = false;
let pendingToggle = false;
let dotNetRef = null;

/**
 * @param {string} canvasId
 */
document.addEventListener("keydown", function (e) {

    if (e.ctrlKey && e.code === "F12") {

        pendingToggle = true;

        e.preventDefault();
    }
});
///**
// * @param {string} canvasId
// */
//canvas.addEventListener("dragover", e => {
//    e.preventDefault();
//});

/**
 * @param {DragEvent} e
 */
//canvas.addEventListener("drop", async e => {

//    e.preventDefault();

//    if (!e.dataTransfer.files.length)
//        return;

//    const file = e.dataTransfer.files[0];

//    const text = await file.text();

//    DotNet.invokeMethodAsync(
//        "Enigma",
//        "LoadProgram",
//        text,
//        file.name);
//});
/**
 * @param {string} canvasId
 */
document.addEventListener("keydown", function (e) {

    if (e.ctrlKey && e.code === "KeyO") {

        e.preventDefault();

        window.enigma.openFileDialog();
    }
});

document.addEventListener(
    "keydown",
    e => {

        window.enigma.dotNetRef.invokeMethodAsync(
            "KeyDown",
            e.key,
            e.ctrlKey,
            e.altKey,
            e.shiftKey);
    });

/** =============================================
 * @type {{ init: (canvasId: string, dotNetRef: any) => void, openFileDialog: () => void, render: (cells: any) => void, renderText: (frame: any) => void, render1: (cells: any) => void, drawTest: () => void }}
 */
window.enigma = {
    dotNetRef: null,

    init: function (canvasId, dotNetRef) {
        this.dotNetRef = dotNetRef;

        const picker =
            document.getElementById("filePicker");

        if (picker) {

            console.log("FILE PICKER FOUND");

            picker.addEventListener(
                "change",
                async function () {

                    console.log("CHANGE EVENT");

                    if (!this.files.length)
                        return;

                    const file = this.files[0];

                    const text =
                        await file.text();

                    await window.enigma.dotNetRef.invokeMethodAsync(
                        "OpenSourceFile",
                        file.name,
                        text);

                    this.value = "";
                });
        }
        else {

            console.log("FILE PICKER NOT FOUND");
        }

        const canvas = document.getElementById(canvasId);
        if (!canvas) {
            console.error('Canvas element not found:', canvasId);
            return;
        }

        // Dimensioni della canvas (in pixel) – devono corrispondere a 90 colonne × 40 righe
        // Imposta la canvas in modo che la larghezza sia 90 * larghezzaCarattere, altezza 40 * altezzaCarattere
        // Se non hai ancora impostato le dimensioni, fallo qui (es. 90*16 = 1440px, 40*20 = 800px)
        canvas.width = 90 * 16;   // Esempio: 16px per carattere
        canvas.height = 40 * 20;  // 20px per riga

        const cellWidth = canvas.width / 90;
        const cellHeight = canvas.height / 40;

        function getCellCoords(e) {
            const rect = canvas.getBoundingClientRect();
            const scaleX = canvas.width / rect.width;
            const scaleY = canvas.height / rect.height;
            let pixelX = (e.clientX - rect.left) * scaleX;
            let pixelY = (e.clientY - rect.top) * scaleY;
            let cellX = Math.floor(pixelX / cellWidth);
            let cellY = Math.floor(pixelY / cellHeight);
            return {
                x: Math.min(89, Math.max(0, cellX)),
                y: Math.min(39, Math.max(0, cellY))
            };
        }

        canvas.addEventListener('mousemove', (e) => {
            const { x, y } = getCellCoords(e);
            this.dotNetRef.invokeMethodAsync('UpdateMouse', x, y);
        });

        canvas.addEventListener('mousedown', (e) => {
            this.dotNetRef.invokeMethodAsync('MouseDown');
        });

        canvas.addEventListener('mouseup', (e) => {
            this.dotNetRef.invokeMethodAsync('MouseUp');
        });

        canvas.addEventListener('dragstart', (e) => e.preventDefault());

        console.log('Enigma JS initialized');
    },
    openFileDialog: function () {

        const picker = document.getElementById("filePicker");

        if (picker)
            picker.click();
    },
    render: function (cells) {
        return;
    },
    renderText: function (frame) {
        if (pendingToggle) {
            monochromeMode = !monochromeMode;
            pendingToggle = false;
            console.log(monochromeMode ? "MONO" : "COLOR");
        }

        const canvas = document.getElementById("enigmaCanvas");
        if (!canvas) return;

        const ctx = canvas.getContext("2d");
        const cols = 90;
        const rows = 40;

        const cellWidth = canvas.width / cols;
        const cellHeight = canvas.height / rows;

        // Reset della tela
        ctx.fillStyle = "black";
        ctx.fillRect(0, 0, canvas.width, canvas.height);

        ctx.font = `${cellHeight}px monospace`;

        let pos = 0;
        const baselineOffset = cellHeight * 0.8;

        for (let y = 0; y < rows; y++) {
            for (let x = 0; x < cols; x++) {
                // Estrae sempre il carattere corrente
                const ch = frame[pos];

                if (monochromeMode) {
                    // Disegna in bianco e salta i successivi 12 caratteri di colore
                    ctx.fillStyle = "white";
                    ctx.fillText(ch, x * cellWidth, y * cellHeight + baselineOffset);
                    pos += 13;
                } else {
                    // Estrae i colori ed avanza il cursore correttamente
                    pos++;
                    const fg = "#" + frame.substr(pos, 6);
                    pos += 6;
                    const bg = "#" + frame.substr(pos, 6);
                    pos += 6;

                    // Sfondo
                    ctx.fillStyle = bg;
                    ctx.fillRect(x * cellWidth, y * cellHeight, cellWidth, cellHeight);

                    // Testo
                    ctx.fillStyle = fg;
                    ctx.fillText(ch, x * cellWidth, y * cellHeight + baselineOffset);
                }
            }
        }
    },
    renderText1: function (frame) {
        if (pendingToggle) {
            monochromeMode = !monochromeMode;
            pendingToggle = false;

            console.log(
                monochromeMode
                    ? "MONO"
                    : "COLOR");
        }

        const canvas = document.getElementById("enigmaCanvas");

        if (!canvas)
            return;

        const ctx = canvas.getContext("2d");

        const cols = 90;
        const rows = 40;

        const cellWidth = canvas.width / cols;
        const cellHeight = canvas.height / rows;

        ctx.fillStyle = "black";
        ctx.fillRect(0, 0, canvas.width, canvas.height);

        ctx.fillStyle = "white";
        ctx.font = `${cellHeight}px monospace`;

        ctx.fillStyle = "white";
        ctx.font = `${cellHeight}px monospace`;

        let pos = 0;

        if (monochromeMode) {

            for (let y = 0; y < rows; y++) {

                for (let x = 0; x < cols; x++) {

                    const ch = frame[pos];
                    pos += 13;

                    ctx.fillStyle = "white";

                    ctx.fillText(
                        ch,
                        x * cellWidth,
                        y * cellHeight + cellHeight * 0.8);
                }
            }

            return;
        }

        for (let y = 0; y < rows; y++) {
            for (let x = 0; x < cols; x++) {
                const ch = frame[pos];
                pos++;

                const fg =
                    "#" +
                    frame.substr(pos, 6);

                pos += 6;

                const bg =
                    "#" +
                    frame.substr(pos, 6);

                pos += 6;

                ctx.fillStyle = bg;

                ctx.fillRect(
                    x * cellWidth,
                    y * cellHeight,
                    cellWidth,
                    cellHeight);

                ctx.fillStyle = fg;

                ctx.fillText(
                    ch,
                    x * cellWidth,
                    y * cellHeight + cellHeight * 0.8);
            }
        }
    },

    drawTest: function () {
        console.log('drawTest called');
        // Funzione opzionale per test
    }
};
window.enigmaRender = function (cells) {
}

window.enigma = {
    dotNetRef: null,

    init: function (canvasId, dotNetRef) {
        this.dotNetRef = dotNetRef;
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
    render: function (cells) {
        return;
    },
    renderText: function (frame) {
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

        let index = 0;

        for (let y = 0; y < rows; y++) {
            for (let x = 0; x < cols; x++) {
                const ch = frame[index++] || ' ';

                ctx.fillText(
                    ch,
                    x * cellWidth,
                    y * cellHeight + cellHeight * 0.8);
            }
        }
    },
    render1: function (cells) {

        const start = performance.now();

        const canvas = document.getElementById('enigmaCanvas');
        if (!canvas) return;
        const ctx = canvas.getContext('2d');
        const cellWidth = canvas.width / 90;
        const cellHeight = canvas.height / 40;

        ctx.font = `${cellHeight}px monospace`;

        for (let i = 0; i < cells.length; i++) {
            const cell = cells[i];

            const x = i % 90;
            const y = Math.floor(i / 90);

            const px = x * cellWidth;
            const py = y * cellHeight;

            ctx.fillStyle = `rgb(${cell.br}, ${cell.bg}, ${cell.bb})`;
            ctx.fillRect(px, py, cellWidth, cellHeight);

            ctx.fillStyle = `rgb(${cell.fr}, ${cell.fg}, ${cell.fb})`;
            ctx.fillText(cell.char, px, py + cellHeight * 0.8);
        }

        const elapsed = performance.now() - start;

        if (elapsed > 20) {
            console.log("SLOW RENDER:", elapsed.toFixed(2), "ms");
        }
    },

    drawTest: function () {
        console.log('drawTest called');
        // Funzione opzionale per test
    }
};
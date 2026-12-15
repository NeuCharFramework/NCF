async page => {
    const admin = 'src/Extensions/Senparc.Xncf.NeuCharChat';
    const check = (condition, message) => { if (!condition) throw new Error(message); };
    await page.setContent(`
        <div class="admin-chat-container">
          <div class="message-item message-assistant ai-thinking live-run-panel is-generating">
            <div class="message-avatar">AI</div>
            <div class="message-content">
              <div class="message-text live-generation-text">
                <div class="live-answer-preview">
                    <p>Streaming answer with <strong>bold text</strong>, <em>emphasis</em>,
                        <a href="#answer">a link</a> and <code>inline code</code>.</p>
                    <ul><li>Nested <strong>list text</strong></li></ul>
                    <pre><code>const answer = 42;</code></pre>
                    <blockquote><p>Quoted answer</p></blockquote>
                    <table><tbody><tr><td>Table answer</td></tr></tbody></table>
                </div>
              </div>
            </div>
          </div>
        </div>`);
    await page.addStyleTag({ path: admin + '/wwwroot/css/Admin/Pages/NeuCharChat/Chat.css' });
    const preview = page.locator('.live-answer-preview');
    const state = () => preview.evaluate(element => {
        const style = getComputedStyle(element);
        return {
            animation: style.animationName,
            background: style.backgroundImage,
            text: Array.from(element.querySelectorAll('p, strong, em, a, code, li, td')).map(node => ({
                tag: node.tagName,
                fill: getComputedStyle(node).webkitTextFillColor,
                animation: getComputedStyle(node).animationName,
                background: getComputedStyle(node).backgroundImage
            }))
        };
    });
    const visiblePixels = async () => {
        const png = await preview.screenshot();
        return page.evaluate(async bytes => {
            const image = await createImageBitmap(new Blob([new Uint8Array(bytes)], { type: 'image/png' }));
            const canvas = document.createElement('canvas');
            canvas.width = image.width;
            canvas.height = image.height;
            const context = canvas.getContext('2d');
            context.drawImage(image, 0, 0);
            const pixels = context.getImageData(0, 0, image.width, image.height).data;
            let count = 0;
            for (let index = 0; index < pixels.length; index += 4) {
                if (pixels[index] < 220 && pixels[index + 1] < 225 && pixels[index + 2] < 230) count++;
            }
            return count;
        }, Array.from(png));
    };
    try {
        await page.emulateMedia({ reducedMotion: 'reduce' });
        const reduced = await state();
        check(reduced.animation === 'none' && reduced.background === 'none', 'Reduced motion must disable the sheen.');
        check(reduced.text.every(node => node.fill !== 'rgba(0, 0, 0, 0)'),
            'Reduced motion must keep all Markdown text visible, including nested formatting.');
        check(await visiblePixels() > 100, 'Reduced-motion text must paint visible pixels, not just remain selectable.');

        await page.emulateMedia({ reducedMotion: 'no-preference' });
        const animated = await state();
        check(animated.text[0].animation === 'liveTextSheen' && animated.text[0].background.includes('linear-gradient'),
            'Normal motion must paint the animated sheen on Markdown elements.');
        check(animated.background === 'none' && animated.text.filter(node => node.fill === 'rgba(0, 0, 0, 0)')
            .every(node => node.background.includes('linear-gradient')),
            'Transparent text must have its own gradient instead of depending on the scrolling container.');
        check(await visiblePixels() > 100, 'Animated text must remain visibly painted.');

        await preview.evaluate(element => {
            element.innerHTML = Array.from({ length: 30 }, (_, index) =>
                `<p>Streaming paragraph ${index} with <strong>nested text</strong>.</p>`).join('');
            element.scrollTop = element.scrollHeight;
        });
        check(await preview.evaluate(element => element.scrollTop > element.clientHeight),
            'The long answer must scroll beyond its first viewport.');
        check(await visiblePixels() > 100, 'Long animated answers must paint visible text after scrolling.');
        await page.emulateMedia({ reducedMotion: 'reduce' });
        check(await visiblePixels() > 100, 'Long reduced-motion answers must remain visible after scrolling.');

        await page.locator('.live-run-panel').evaluate(element => element.classList.remove('is-generating'));
        const completed = await state();
        check(completed.animation === 'none' && completed.text.every(node => node.fill !== 'rgba(0, 0, 0, 0)'),
            'Completed answers must return to ordinary visible Markdown.');
        return 'Live answer checks passed: reduced motion, per-element sheen, nested Markdown, long scrolling and completed answers.';
    } finally {
        await page.emulateMedia({ reducedMotion: 'no-preference' });
    }
}

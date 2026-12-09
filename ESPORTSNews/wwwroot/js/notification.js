document.addEventListener("DOMContentLoaded", () => {
    const notification = document.querySelector(".notification");
    if (!notification) return;
    const progress = notification.querySelector(".notification_progress");

    // Fade-in Animation (Simulates @keyframes fade-in)
    let opacity = 0;
    let translateY = 30;
    let fadeInStep = 0;
    const fadeInInterval = setInterval(() => {
        if (fadeInStep === 5) { // %5 of animation
            notification.style.visibility = "visible";
            notification.style.transform = "translateY(0)";
        }

        if (fadeInStep >= 95) { // %95 of animation
            clearInterval(fadeInInterval);
            notification.style.opacity = 1;
            notification.style.transform = "translateY(0)";

            // Trigger progress bar animation
            progress.style.transition = "transform 1.5s linear"; // Adjusted to 1.5s for shorter duration
            progress.style.transform = "scaleX(1)";

            // Fade-out after the progress completes
            setTimeout(() => {
                let fadeOutOpacity = 1;
                const fadeOutInterval = setInterval(() => {
                    fadeOutOpacity -= 0.05;
                    notification.style.opacity = fadeOutOpacity;

                    if (fadeOutOpacity <= 0) {
                        notification.style.visibility = "hidden";
                        clearInterval(fadeOutInterval);
                    }
                }, 50);
            }, 1500); // Progress duration = 1.5s
        }

        // Incremental step of fade-in effect
        opacity += 0.05;
        translateY -= 1.5;
        notification.style.opacity = opacity;
        fadeInStep++;
    }, 50);
});

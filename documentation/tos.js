/*
 * Terms of Service update notice.
 *
 * When the Terms of Service change:
 *   1. Set TOS_VERSION to the new "Last updated" date (YYYY-MM-DD).
 *   2. Set TOS_CHANGED to the same date in words, as shown in the notice.
 *   3. Update the "Last updated" date on terms.html.
 *
 * Visitors then see the notice again until they click Agree.
 * The choice is kept only in this browser (local storage). Nothing is sent anywhere.
 */
(function () {
  "use strict";

  var TOS_VERSION = "2026-12-25";
  var TOS_CHANGED = "December 25, 2026";
  var STORAGE_KEY = "rovian-tos-accepted";

  function readAccepted() {
    try {
      return window.localStorage.getItem(STORAGE_KEY);
    } catch (e) {
      return null;
    }
  }

  function saveAccepted() {
    try {
      window.localStorage.setItem(STORAGE_KEY, TOS_VERSION);
    } catch (e) {
      // Storage can be blocked by browser settings. The notice then shows on each visit.
    }
  }

  if (readAccepted() === TOS_VERSION) return;

  function showNotice() {
    var backdrop = document.createElement("div");
    backdrop.className = "tos-backdrop";
    backdrop.id = "tos-notice";

    var dialog = document.createElement("div");
    dialog.className = "tos-dialog";
    dialog.setAttribute("role", "dialog");
    dialog.setAttribute("aria-modal", "true");
    dialog.setAttribute("aria-labelledby", "tos-title");
    dialog.setAttribute("aria-describedby", "tos-text");
    backdrop.appendChild(dialog);
    document.body.appendChild(backdrop);
    document.body.classList.add("tos-open");

    var view = "notice";

    function close() {
      if (backdrop.parentNode) backdrop.parentNode.removeChild(backdrop);
      document.body.classList.remove("tos-open");
    }

    function render() {
      while (dialog.firstChild) dialog.removeChild(dialog.firstChild);

      var heading = document.createElement("h2");
      heading.id = "tos-title";
      var text = document.createElement("p");
      text.id = "tos-text";

      if (view === "declined") {
        heading.textContent = "You did not agree";
        text.textContent =
          "You need to accept the Terms of Service to use the Rovian website. " +
          "You can still read them, or change your mind below.";
      } else {
        heading.textContent = "Terms of Service updated";
        text.textContent =
          "We updated the Rovian Terms of Service on " + TOS_CHANGED + ". " +
          "Please review them before you keep using this website or Rovian.";
      }

      dialog.appendChild(heading);
      dialog.appendChild(text);

      var actions = document.createElement("div");
      actions.className = "tos-actions";

      var read = document.createElement("a");
      read.className = "btn btn-secondary";
      read.href = "terms.html";
      read.textContent = "Read the Terms of Service";
      actions.appendChild(read);

      var agree = document.createElement("button");
      agree.type = "button";
      agree.className = "btn btn-primary";
      agree.textContent = "Agree";
      agree.addEventListener("click", function () {
        saveAccepted();
        close();
      });
      actions.appendChild(agree);

      if (view !== "declined") {
        var decline = document.createElement("button");
        decline.type = "button";
        decline.className = "btn btn-secondary";
        decline.textContent = "Disagree";
        decline.addEventListener("click", function () {
          view = "declined";
          render();
        });
        actions.appendChild(decline);
      }

      dialog.appendChild(actions);
      agree.focus();
    }

    // Keep keyboard focus inside the dialog while it is open.
    backdrop.addEventListener("keydown", function (event) {
      if (event.key !== "Tab") return;
      var items = dialog.querySelectorAll("a[href], button");
      if (!items.length) return;
      var first = items[0];
      var last = items[items.length - 1];
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    });

    render();
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", showNotice);
  } else {
    showNotice();
  }
})();

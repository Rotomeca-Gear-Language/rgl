/* Script du site de rgl doc : thème, filtre de l'arborescence, sommaire actif, copie du code. Petit, sans framework : la page reste lisible sans lui. */
(function () {
  "use strict";
  var root = document.documentElement, key = "rgl-doc-theme";

  // Bascule code / code-dark, mémorisée.
  try { var saved = localStorage.getItem(key); if (saved) root.dataset.theme = saved; } catch (e) {}
  var toggle = document.getElementById("rgl-theme-toggle");
  if (toggle) {
    if (root.dataset.theme === "code-dark") toggle.setAttribute("selected", "");
    toggle.addEventListener("click", function () {
      var next = root.dataset.theme === "code-dark" ? "code" : "code-dark";
      root.dataset.theme = next;
      try { localStorage.setItem(key, next); } catch (e) {}
    });
  }

  // Filtre de l'arborescence : masque les liens qui ne contiennent pas la saisie (sans casse ni accents).
  function fold(text) { return text.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase(); }
  var filter = document.querySelector('rds-input-search[name="filtre"]');
  var tree = document.querySelector(".rgl-tree");
  if (filter && tree) {
    var opened = null;
    var apply = function () {
      var query = fold(filter.value || "").trim();
      var links = tree.querySelectorAll("a");
      var groups = tree.querySelectorAll("details");
      if (opened === null) { opened = []; groups.forEach(function (d) { opened.push(d.open); }); }
      if (query === "") {
        links.forEach(function (a) { a.hidden = false; });
        groups.forEach(function (d, i) { d.hidden = false; d.open = opened[i]; });
        opened = null;
        return;
      }
      links.forEach(function (a) { a.hidden = !fold(a.textContent).includes(query); });
      // Du plus profond au plus haut : un groupe reste visible s'il garde un lien visible.
      Array.prototype.slice.call(groups).reverse().forEach(function (d) {
        var keep = d.querySelector("a:not([hidden])") !== null;
        d.hidden = !keep;
        if (keep) d.open = true;
      });
    };
    filter.addEventListener("input", apply);
    filter.addEventListener("change", apply);
  }

  // Sommaire de droite : le lien de la section visible porte la classe « on ».
  var toc = document.querySelectorAll(".toc a[href^='#']");
  if (toc.length && "IntersectionObserver" in window) {
    var byId = {};
    toc.forEach(function (a) { byId[a.getAttribute("href").slice(1)] = a; });
    var observer = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (!entry.isIntersecting) return;
        toc.forEach(function (a) { a.classList.remove("on"); });
        var link = byId[entry.target.id];
        if (link) link.classList.add("on");
      });
    }, { rootMargin: "0px 0px -70% 0px" });
    Object.keys(byId).forEach(function (id) {
      var target = document.getElementById(id);
      if (target) observer.observe(target);
    });
  }

  // Copie du code : le bouton copie le texte du <pre> de son bloc.
  document.querySelectorAll('rds-icon-button[icon="copy"]').forEach(function (button) {
    button.addEventListener("click", function () {
      var block = button.closest(".rd-code");
      var pre = block && block.querySelector("pre");
      if (!pre || !navigator.clipboard) return;
      navigator.clipboard.writeText(pre.textContent).then(function () {
        if (window.Rotomeca && window.Rotomeca.toast) window.Rotomeca.toast("Code copié");
      });
    });
  });
})();

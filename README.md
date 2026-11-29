# Darian Robert — Portfolio

Source for my [portfolio](https://darianrobert.github.io/), hosted on GitHub Pages. It introduces my background, skills, personal software and university team projects, with links to my GitHub repositories.

## Known Sky

Known Sky is my personal C# and WPF desktop project for Windows. It turns subjects and topics into a map you can explore, with offline notes, diagram annotations, recall questions and a study planner.

[View source and setup guide](https://github.com/DarianRobert/DarianRobert.github.io/tree/main/projects/known-sky) · [Download for Windows x64](https://github.com/DarianRobert/DarianRobert.github.io/releases/download/known-sky-v1.5.1/Known_Sky_Windows_x64.zip) · [See the portfolio entry](https://darianrobert.github.io/#known-sky-title)

## Built with

Semantic HTML, responsive CSS and progressive-enhancement JavaScript. No framework, package installation or build step is required.

The desktop layout expands to 1,480px, with larger text and more space inside project panels. Project summaries use two columns on laptops and three from 1,600px; phones keep a single column. Long paragraphs and the printable résumé retain their own reading widths.

| Path | Purpose |
| --- | --- |
| `index.html` | Introduction, About, ten project groups, skills, background and contact |
| `resume.html` | Online résumé with print and one-page PDF download options |
| `style.css` | Shared layout, responsive, reduced-motion and print styles |
| `script.js` | Mobile navigation, project filtering, current section and print controls |
| `favicon.svg` | Portfolio monogram |
| `images/` | Project images and social preview |
| `robots.txt`, `sitemap.xml` | Public-page discovery |

## Preview locally

```bash
git clone https://github.com/DarianRobert/DarianRobert.github.io.git
cd DarianRobert.github.io
python -m http.server 8000
```

Open `http://localhost:8000` in your browser. Stop the server with Ctrl+C. Google Fonts requires an internet connection; CSS provides fallback fonts. Content, repository links and project disclosures remain available without JavaScript.

## Updating content

The CSS and JavaScript links in both HTML pages include a content version. Refresh those version strings when changing the assets so returning visitors receive the update.

- Edit project articles in `index.html`. Set `data-category` to `software`, `ml` or `systems` for filtering. JavaScript calculates the total; also update the initial all-work count and status text when changing the number of projects.
- DnD Trading's application and website form one project group. Known Sky is a separate personal desktop project.
- Keep technologies, results and contributions consistent with the project READMEs. Preserve team attribution and avoid implying sole authorship or production deployment.
- Honours is in progress. Update the portfolio and résumé together when the final outcome is confirmed.
- The banknote sample comes from `test_images/R10/1.jpg` in [SA Banknote Recognition](https://github.com/DarianRobert/SA-Banknote-Recognition). The DnD diagram is an architecture overview, not an application screenshot.
- Existing unused project illustrations remain in `images/`. Current project imagery uses the Known Sky orbit preview, the banknote test sample, cardiovascular report plot and soil-moisture prototype photograph.

## Check before publishing

Review links, keyboard navigation, the mobile menu, all four filters, expanded project details, the résumé and print layout. Check desktop and narrow-screen layouts. The site respects reduced-motion settings and uses the standard pointer.

Changes pushed to `main` are published by the existing GitHub Pages workflow.

## Optional JavaScript checks

The site itself still needs no build step. With Node 22.22.2, 24.15.0 or newer supported by jsdom, run:

```bash
npm ci
npm test
```

Five DOM checks cover filters, links to hidden projects, menu interactions, section highlighting and progressive controls. They use the actual HTML and script with simulated browser observer/media events; they do not check visual layout.

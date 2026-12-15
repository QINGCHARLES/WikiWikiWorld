# Magazedia culture selector

Open [the local selector](https://en.magazedia.com.localhost:7126/CultureSelect) to bypass the bare domain's automatic language redirect. Only Magazedia loads the [globe module](../src/WikiWikiWorld.Web/wwwroot/js/culture-globe.js) and its [local Three.js build](../src/WikiWikiWorld.Web/wwwroot/js/vendor/three-0.185.0/README.md).

The globe turns once every two minutes. Drag horizontally to turn it or vertically to tilt it. Rotation resumes from that view on release. The arrow keys control both axes. The globe pauses while the tab is hidden.

Only browsers requesting reduced motion show the pause/play button and use a three-minute rotation. Turning off reduced motion hides the button and resumes normal rotation. Turning it back on restores the previous pause/play choice for this page.

## Artwork

The [globe assets](../src/WikiWikiWorld.Web/wwwroot/images/magazedia/globe) ship with the page. The two US magazine covers are downsampled to 144 × 192 WebP. The mosaics use the covers' own colors under white lighting.

* Land uses [Life, 13 March 1924](https://images.theconversation.com/files/655058/original/file-20250313-56-9qzz8e.jpg), the Saint Patrick's Number. [The Conversation credits Wikimedia Commons](https://www.upo.es/diario/theconversation/2025/03/cuando-san-patricio-cruzo-el-mar-el-exilio-irlandes-y-la-monarquia-hispanica/).
* Oceans use [Amazing Stories, August 1927](https://commons.wikimedia.org/wiki/File:Amazing_Stories_1927_08.jpg), illustrated by Frank R. Paul.
* `land.png` is an alpha mask made with [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/). Rasterize the [1:50m land polygons](https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_50m_land.geojson) as opaque white over transparency, using even-odd fill per polygon. Map longitude −180° to 180° and latitude 90° to −90° across a 2048 × 1024 canvas.

## Changing the covers

`TileCovers` takes a collection per surface. The first version passes one decoded image for each. More issues can share the same sphere and texture by changing which image each tile draws.

After an artwork or lighting change, refresh `preview.webp` by capturing the first Three.js frame at 800 × 800 with a transparent background, excluding the controls and CSS glow. With JavaScript or WebGL disabled, check that this image appears and the language links remain usable. With WebGL enabled, test automatic rotation with both motion preferences, pause and resume, drag, tap, arrow keys and resizing.

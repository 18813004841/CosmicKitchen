# 一笔开席 · 日夜餐厅美术
本版用内置 imagegen 生成场景和图集。店内招牌文字随物件绘制，面板文字、订单和连线由预览程序绘制。预览专用素材放在 [art](./art/) 下，餐厅物件、菜单黑板、顾客图集和订单图标与游戏共用。运行 `node bundle.cjs` 可把贴图、营业音乐和页面打包为离线试玩文件。

[订单爪印](../../Assets/Art/Resources/OrderPaw.png) 与 [未完成标记](../../Assets/Art/Resources/OrderPending.png) 使用 Lucide 的 PawPrint 和 CircleDashed 图标，已在 PNG 中保留 ISC 许可声明。

## 餐厅大厅与排班

团结引擎和离线预览共用下列内置 imagegen 生成的素材。招募和排班挂在左侧，右侧是员工宿舍和账本。营业招牌和菜单黑板保留在前景。白边表示可点击，员工不加描边。宿舍只展示已招募员工。

大厅底图为 941 × 1672，入口热区使用左上角坐标。两张透明图集为 1254 × 1254，按从左到右、从上到下的顺序排列。切片坐标见 [LobbyProps.cs](../../Assets/Scripts/Restaurant/LobbyProps.cs) 和 [kitchen.js](./kitchen.js)。网页沿用原有五人名单。

### [DinerLobby.png](../../Assets/Art/Resources/DinerLobby.png)

底图只保留家具和装饰。七个入口各自保存为独立透明 PNG，替换时请保留原有透明边距。位置由 LobbyProps.cs 和 kitchen.css 控制，按压时只缩放图像，点击范围固定。

- [招募](../../Assets/Art/Resources/DinerRecruit.png)　296 × 420
- [排班](../../Assets/Art/Resources/DinerSchedule.png)　296 × 422
- [员工宿舍](../../Assets/Art/Resources/DinerDorm.png)　364 × 494
- [菜单](../../Assets/Art/Resources/DinerMenu.png)　412 × 460
- [开门营业](../../Assets/Art/Resources/DinerOpen.png)　504 × 266
- [账本](../../Assets/Art/Resources/DinerLedger.png)　406 × 400

#### 底图修补提示词

Precise inpainting, same exact 941x1672 vertical game background. Produce clean plate removing all six outlined objects and every character of text, their white outlines, shadows and glow. Remove ONLY the two white paper clipboards 招募 and 排班 from their wooden mounting board at left (keep empty brown wooden mounting board), the entire green door including its frame employee sign porthole and handle (fill behind with continuous cream wall and wooden wainscot), cash register on countertop, glowing red sign on counter front (restore sage green paneling), and foreground blackboard menu easel (complete left stool legs and tiled floor). No words, no doors, no signs, no menu. Preserve every other pixel and exact geometry, colors and proportions: lamps, huge star window, little wood shelf with plates and plant, empty board, wood countertop starts at 55.4% from top, stools, cup and plant, tiled floor. No changes to view framing or artistic style.

#### 入口图集提示词

Extract exactly the 6 white outlined clickable objects of this game UI as a single landscape transparent sprite sheet, 3 equal columns and 2 equal rows with clean transparent gutters, one isolated sticker sprite per cell, centered, generous space between. Keep the EXACT SAME appearance, shape, crisp white sticker outline, colors and simplified Chinese labels as original, no embellishments. Top row from left: (1) the cream paper with brass clip at top and label 招募 and red megaphone, NO wood backing; (2) similar cream paper brass clip labeled 排班 and green check marks, NO wood backing; (3) entire pale mint arched door with brass porthole, handle and overhead nameplate 员工宿舍 and cream frame, flat bottom, no cash register in front. Bottom row from left: (4) original little freestanding angled menu easel full with feet and black board reading 菜单 and food icons, (5) original wide horizontal glowing red scalloped gold trimmed sign 开门营业 with small sunrise, white outline, (6) original green brass cash register with receipt crank and 账本 label. True transparent alpha everywhere else, NO background, no surrounding room, no board shared by objects, no shadows outside sticker edges. Make each whole object fit fully in its own square cell of an invisible grid. Exactly six, no extra lettering or graphics.

#### 原始合成图提示词

Precise inpainting. Remove ONLY the three alien employees behind the bar from this game background, fill in the obscured bit of cream and wood wall and plain bar top naturally. The restaurant is empty of people, leave an entirely CLEAR EMPTY gap behind the counter for our own characters to be added at runtime. Preserve every other pixel including the cash register, two paper notices, staff door, menu board, illuminated red sign, all six white sticker outlines, exact Chinese words 招募 排班 员工宿舍 账本 开门营业 菜单 unchanged, space window and lighting. No new objects at all. Same tall portrait framing.

### [DinerStaffA.png](../../Assets/Art/Resources/DinerStaffA.png)

Luma、Yan、Jinjin、Bobo。

Create one square transparent GAME CHARACTER SPRITE SHEET with exactly four separate isolated waist-up portraits on 2 columns by 2 rows regular square cell grid. Image 1 is ONLY the painterly 2.5D art direction reference. Images 2-5 are the 4 characters in order. Repaint each as a warmly lit, softly modeled high-end stylized 3D animated feature character, beautiful sculpted rounded silhouettes, expressive appealing friendly faces, larger heads and soft material details matching the three employees of image 1 exactly. All face the camera, arms relaxed at sides, happy. Preserve distinctive outfits and species. Each is a WAIST UP CUTOUT showing full head, accessories, and torso cropped along a clean flat horizontal cut at waist for placing behind a counter. No legs. No counter. No surrounding sticker outlines. No environment. No words, no panels, no borders. TRUE TRANSPARENT ALPHA. Separate with ample transparent padding on all sides of each character including between rows. No overlapping or touching. Each portrait centered precisely inside its own invisible square cell, at x=25,75 percent; y=25 and 75 percent. Equal height. TOP LEFT 1 TOP RIGHT 2 BOTTOM LEFT 3 BOTTOM RIGHT 4. (1) orange stocky fire-haired chef in dark apron and red check towel EXACTLY as middle in image 1. (2) elegant purple crescent moon alien with eyelashes, tilted mini cherry chef hat on one tip and pink cake dress. (3) turquoise cyclops angler alien with single glowing blue antenna in pink tropical shirt EXACTLY like right in image 1. (4) smiling lime green leaf gardener alien with TWO eyes on stalks and little green sprout in between, wears leafy toga with rope belt. All FOUR separated with transparent air between. No outline.

### [DinerStaffB.png](../../Assets/Art/Resources/DinerStaffB.png)

AuntGu、Motuan、Rongqiu、Taoyu。

Create one square transparent GAME CHARACTER SPRITE SHEET with exactly four separate isolated waist-up portraits on 2 columns by 2 rows regular square cell grid. Image 1 is ONLY the painterly 2.5D art direction reference. Images 2-5 are the 4 characters in order. Repaint each as a warmly lit, softly modeled high-end stylized 3D animated feature character, beautiful sculpted rounded silhouettes, expressive appealing friendly faces, larger heads and soft material details matching the three employees of image 1 exactly. All face the camera, arms relaxed at sides, happy. Preserve distinctive outfits and species. Each is a WAIST UP CUTOUT showing full head, accessories, and torso cropped along a clean flat horizontal cut at waist for placing behind a counter. No legs. No counter. No surrounding sticker outlines. No environment. No words, no panels, no borders. TRUE TRANSPARENT ALPHA. Separate with ample transparent padding on all sides of each character including between rows. No overlapping or touching. Each portrait centered precisely inside its own invisible square cell, at x=25,75 percent; y=25 and 75 percent. Equal height. TOP LEFT 1 TOP RIGHT 2 BOTTOM LEFT 3 BOTTOM RIGHT 4. (1) blue crystal head alien mechanic with crystal crest, black vest and metal shoulder armor, yellow overalls tied around waist. (2) turquoise octopus chef wearing tall puffy white chef hat and red Chinese jacket with gold clasps, three curled tentacles per side, exactly like left character of image 1. (3) fluffy lavender four-eared rabbit with two front teeth and orange yellow horizontal striped polo. (4) coral pink long-necked bird waitress with yellow beak and 2 tall eyestalks, teal dress with white collar and apron. All FOUR separated with transparent air between. No outline.

## 厨房设备与弹窗

[DinerStations.png](../../Assets/Art/Resources/DinerStations.png) 放在排班和宿舍之间的墙架上。厨房设备、替换上阵和暂停面板共用 [CrewClipboard.png](../../Assets/Art/Resources/CrewClipboard.png)，设备图标来自 [CounterAtlas.png](../../Assets/Art/Resources/CounterAtlas.png)。

### MenuBoard.png

Use case: stylized-concept. Make a single very clean tall portrait GAME ART PROP on fully transparent alpha. A close-up of the beautifully crafted blank blackboard from the cozy Cosmic Kitchen sidewalk restaurant menu easel, but with NO LEGS. Orthographic straight on, ZERO perspective, clean symmetrical rectangle, tall vertical 2:3 aspect, perfectly axis-aligned, edge to edge with tiny 2% safe margins. Just the physical board. A warm polished honey wood frame with bevel, slim golden brass inner lip and gold dome screw in each corner. Top edge covered by a very short glossy scalloped red and cream striped canvas awning across the full width, no more than 9% of the height. Cozy, high-end, hand painted soft rounded 2.5D casual game art with specular highlights, light from upper left. ENTIRE CENTER MUST BE COMPLETELY BLANK, very dark, desaturated bottle green matte chalkboard surface with an extremely subtle rubbed chalk texture. The wood frame is NARROW (4% of the board width each side), straight vertical sides. 92% of the width of the image is the usable dark green writing surface from below the awning until the narrow wooden foot trim. At the bottom a thin wood lip extending across the width, a couple of tiny pieces of pink and cream chalk sitting on this little ledge on the right. Nothing else. No food, NO lettering, no graphics on the chalk surface. NO text, NO characters, NO writing, NO decorative drawings, NO icons, NO lettering anywhere. NO easel legs. NO background, NO environment, NO wall. Just one empty rectangular menu board as large as possible on the transparent canvas, no surrounding elements.

## 日间餐厅
[SunlitDiner.png](./art/SunlitDiner.png) 使用夜间餐厅原图作为编辑底图。

Use case: lighting-weather. Image 1 is the edit target, our game's nighttime background. Create its bright daytime counterpart in EXACTLY the same aspect ratio, preserve every object's position, framing and character of illustration. Turn the night into glorious sunny midmorning light. Keep all layout intact, but the panorama of space outside the main window is a luminous light azure blue with small puffy peach clouds on the distant horizon, tiny stars and the same floating ringed planet. The star-shaped pendant lamps are still there but not lit. Golden sunbeams from the upper left run over the citrus trees, counter and tabletops. The teal panels are bright tropical turquoise enamel, metallic trims in warm gold. The tiled floor is a luminous friendly warm light cream and apricot color, strong reflected light. The kitchen walls are warm ivory with pictorial bright mint aqua accents. High-end 2.5D polished casual game, sunny and colorful, well defined silhouettes, avoid blown highlights. No UI, no text, no characters. Maintain original vertical portrait image composition.

## 食材、菜品与账本图标
[DinerIcons.png](./art/DinerIcons.png) 为 4 × 4 透明图集。

Use case: stylized-concept. A polished square 4-by-4 game ASSET SPRITE SHEET on a fully transparent background. 16 separate UI icons, illustrated in the same premium, luscious 2.5D cartoon game style for a whimsical interstellar diner game. Each sprite fills about 76% of its invisible square cell, centered precisely horizontally AND vertically, equally-spaced rows and columns, identical scale, generous transparent padding around all sides. No outer padding beyond the individual cells. No card backgrounds, no tile outlines, no text, no lettering, no numerals, NO shadows cast on the background. Each icon stands alone.
ROW 1, exactly 4 icons from left to right: (1) a single triangular wedge of bright yellow holey cheese, (2) one glossy plump RED tomato with green leaf calyx, (3) a cute open burlap sack of white flour, (4) a fresh green head of curly lettuce.
ROW 2: (1) one thick marbled raw red beef steak, (2) two eggs one cracked open to reveal a sunny orange yolk in the shell, (3) a nest of curled golden uncooked noodles by itself, (4) two little golden potatoes one cut in half.
ROW 3: (1) colorful leafy garden salad with cherry tomatoes in a turquoise bowl with a little gold star on the front, (2) a perfect burger in a sesame bun with lettuce cheese tomato and a big patty, (3) one triangular slice of pepperoni pizza with cheese pull, (4) navy blue bowl of beef ramen with sliced beef a halved egg and green onions.
ROW 4: (1) a round red soup pot of tomato potato soup with two yellow crescent potatoes and parsley garnish, (2) an adorable round puffy pearl-white chef hat with a turquoise and gold band with a golden star pin centered, (3) two fanned indigo and purple collectible game hero cards with an ornate golden star in center, small burst of stardust, (4) a red leather account book with a golden clasp and a gold coin. 
Exceptional tactile toy-like materials, luxurious hand-painted highlights, soft lower-right occlusion and upper-left light, plump and chunky forms, a delicate darker local color rim, warm saturated colors. Pristine silhouettes easy to read at 48 pixels. The ingredients in first 2 rows are just food with no bowls, NO PLATES. Sharp, commercial grade, bright and cheerful. The four by four grid is invisible, no lines. All backgrounds transparent.

## 顾客头像和太阳
[DayGuests.png](../../Assets/Art/Resources/DayGuests.png) 为 3 × 2 透明图集。按顺序使用以下项目原图。

- [Guest_Luma](../../Assets/Art/Resources/Restaurant/Guests/Guest_Luma/South.png)
- [Guest_Bobo](../../Assets/Art/Resources/Restaurant/Guests/Guest_Bobo/South.png)
- [Guest_Yan](../../Assets/Art/Resources/Restaurant/Guests/Guest_Yan/South.png)
- [Guest_AuntGu](../../Assets/Art/Resources/Restaurant/Guests/Guest_AuntGu/South.png)
- [Guest_Jinjin](../../Assets/Art/Resources/Restaurant/Guests/Guest_Jinjin/South.png)

Use case: style-transfer. Turn the 5 supplied individual character drawings for our game into a high quality CHARACTER PORTRAIT ATLAS of 6 heads, exactly 3 columns and 2 rows (landscape 3:2). The 5 reference drawings are targets in order, the 6th icon is a new one. Make a polished, cohesive set of premium 2.5D mobile-game talking head cutouts with the same personalities and memorable shapes from our drawings. NO full bodies! Only LARGE FRONT-FACING HEADS and a little shoulder or collar. Charming dimensional cartoon rendering, rounded chunky sculpted forms with smooth hand-painted gradient lighting, glossy highlights, soft shadows, luminous colors, sparkly eyes and big happy expressions. Distinctive and appealing at 64px. Clear thin colored edge lines. 
Implied uniform grid of 6 equal square cells. Center each face at each cell center so it can be safely cropped to a circle later, 10% transparent padding around, with NO collisions or overlapping between different faces. All 6 icons must be approximately the same size, fill 80% of respective imaginary square. Isolated sprites on completely transparent background, no backing circles, no frames, no marks, no text, no labels. 
Top row left to right: Image 1 smiley yellow pufferfish with blue crest, two front teeth, red Hawaiian shirt. Image 2 happy mint green alien backpacker with frog-like eye stalks and yellow hoodie. Image 3 lavender manta ray lady wearing a straw sunhat and hibiscus flower.
Bottom row left to right: Image 4 orange jellyfish grandma with purple cat eye glasses, pearls and floral purple collar. Image 5 pink shrimp sailor with a white sailor cap and striped collar. In the sixth cell draw a sunny smiling golden orange sun icon with short round pointed rays, two tiny happy crescent eyes, pink cheeks, cute grin. Preserve the order and identity of each image. Two straight rows of three, heads only, transparent!

## 助手头像和秒表
[Crew.png](./art/Crew.png) 为 3 × 2 透明图集。按顺序使用以下项目原图。

- [Bobo.png](../../../../CosmicKitchen-CrewCards/portraits/Bobo.png)
- [Luma.png](../../../../CosmicKitchen-CrewCards/portraits/Luma.png)
- [Yan.png](../../../../CosmicKitchen-CrewCards/portraits/Yan.png)
- [AuntGu.png](../../../../CosmicKitchen-CrewCards/portraits/AuntGu.png)
- [Jinjin.png](../../../../CosmicKitchen-CrewCards/portraits/Jinjin.png)

Use case: style-transfer. Turn the 5 supplied individual character drawings for our game into a high quality CHARACTER PORTRAIT ATLAS of 6 heads, exactly 3 columns and 2 rows (landscape 3:2). The 5 reference drawings are targets in order, the 6th icon is a new one. Make a polished, cohesive set of premium 2.5D mobile-game talking head cutouts with the same personalities and memorable shapes from our drawings. NO full bodies! Only LARGE FRONT-FACING HEADS and a little shoulder or collar. Charming dimensional cartoon rendering, rounded chunky sculpted forms with smooth hand-painted gradient lighting, glossy highlights, soft shadows, luminous colors, sparkly eyes and big happy expressions. Distinctive and appealing at 64px. Clear thin colored edge lines. 
Implied uniform grid of 6 equal square cells. Center each face at each cell center so it can be safely cropped to a circle later, 10% transparent padding around, with NO collisions or overlapping between different faces. All 6 icons must be approximately the same size, fill 80% of respective imaginary square. Isolated sprites on completely transparent background, no backing circles, no frames, no marks, no text, no labels. 
Top row left to right: Image 1 green alien sprout gardener with eye stalks, lime face, leaves. Image 2 big happy lava cook, orange-red skin and burning flame hair, leather apron collar. Image 3 purple crescent moon-shaped pastry chef with little white chef hat decorated with a cherry. 
Bottom row from left: Image 4 smiling blue crystal alien with chunky sapphire shaped head, cyan crystals as hair and a yellow scarf. Image 5 turquoise slim angler alien with ONE large eye, a glowing light bulb on its antenna, red island shirt. In the last cell include an ICON of a classic stopwatch in gold with a white clock face, dark hands, red pusher button and teal enamel side trim. Preserve the order and identity of each image. Two straight rows of three, heads only, real transparent alpha, no backgrounds!

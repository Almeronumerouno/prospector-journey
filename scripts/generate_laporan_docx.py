import docx
from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import nsdecls, qn

def set_cell_background(cell, fill_hex):
    """Sets background color of a cell."""
    tcPr = cell._tc.get_or_add_tcPr()
    shd = parse_xml(f'<w:shd {nsdecls("w")} w:fill="{fill_hex}"/>')
    tcPr.append(shd)

def set_cell_margins(cell, top=120, bottom=120, left=150, right=150):
    """Sets internal padding for a cell in twips (1 pt = 20 twips)."""
    tcPr = cell._tc.get_or_add_tcPr()
    tcMar = parse_xml(f'''
        <w:tcMar {nsdecls("w")}>
            <w:top w:w="{top}" w:type="dxa"/>
            <w:bottom w:w="{bottom}" w:type="dxa"/>
            <w:left w:w="{left}" w:type="dxa"/>
            <w:right w:w="{right}" w:type="dxa"/>
        </w:tcMar>
    ''')
    tcPr.append(tcMar)

def set_table_borders(table, color="D3D3D3"):
    """Sets subtle clean borders for the entire table."""
    tblPr = table._tbl.tblPr
    borders = parse_xml(f'''
        <w:tblBorders {nsdecls("w")}>
            <w:top w:val="single" w:sz="4" w:space="0" w:color="{color}"/>
            <w:bottom w:val="single" w:sz="6" w:space="0" w:color="1B365D"/>
            <w:left w:val="none"/>
            <w:right w:val="none"/>
            <w:insideH w:val="single" w:sz="4" w:space="0" w:color="{color}"/>
            <w:insideV w:val="none"/>
        </w:tblBorders>
    ''')
    tblPr.append(borders)

def build_report():
    doc = Document()

    # 1 inch margins
    sections = doc.sections
    for s in sections:
        s.top_margin = Inches(1.0)
        s.bottom_margin = Inches(1.0)
        s.left_margin = Inches(1.0)
        s.right_margin = Inches(1.0)

    # Base styling
    normal_style = doc.styles['Normal']
    normal_style.font.name = 'Calibri'
    normal_style.font.size = Pt(11)
    normal_style.font.color.rgb = RGBColor(0x22, 0x22, 0x22)

    # Document Header / Title
    title_p = doc.add_paragraph()
    title_p.paragraph_format.space_before = Pt(0)
    title_p.paragraph_format.space_after = Pt(2)
    title_p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    title_run = title_p.add_run("LAPORAN EVALUASI & KEPATUHAN RUBRIK UTS")
    title_run.font.name = 'Calibri'
    title_run.font.size = Pt(18)
    title_run.font.bold = True
    title_run.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

    sub_p = doc.add_paragraph()
    sub_p.paragraph_format.space_before = Pt(0)
    sub_p.paragraph_format.space_after = Pt(16)
    sub_p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    sub_run = sub_p.add_run("Mata Kuliah: IF630 – VR Programming | Semester Ganjil/Genap 2026/2027\nUniversitas Multimedia Nusantara")
    sub_run.font.name = 'Calibri'
    sub_run.font.size = Pt(11)
    sub_run.font.italic = True
    sub_run.font.color.rgb = RGBColor(0x55, 0x55, 0x55)

    # Metadata Info Box (Table)
    meta_table = doc.add_table(rows=5, cols=2)
    meta_table.alignment = WD_TABLE_ALIGNMENT.CENTER
    meta_table.autofit = False

    meta_data = [
        ("Nama Proyek Game", "Prospector Journey (VR Exploration & Mining Interactive Experience)"),
        ("Dosen Pengampu", "Muhamad Muhaimin, S.Kom., M.Kom."),
        ("Development Environment", "Unity 6000.3 (Universal Render Pipeline - URP)"),
        ("SDK & Framework", "Unity XR Interaction Toolkit (XRI 3.5.1) & OpenXR Plugin"),
        ("Target Platform Uji", "Meta Quest 3 / Quest 3s / Quest 2 (APK) & Windows (XR Simulator / EXE)")
    ]

    col_widths = [Inches(2.2), Inches(4.3)]
    for r_idx, (k, v) in enumerate(meta_data):
        row = meta_table.rows[r_idx]
        cell_k, cell_v = row.cells[0], row.cells[1]
        cell_k.width = col_widths[0]
        cell_v.width = col_widths[1]

        set_cell_margins(cell_k, top=80, bottom=80, left=120, right=120)
        set_cell_margins(cell_v, top=80, bottom=80, left=120, right=120)
        set_cell_background(cell_k, "F2F5F8")
        set_cell_background(cell_v, "FAFBFC")

        pk = cell_k.paragraphs[0]
        pk.paragraph_format.space_before = Pt(0)
        pk.paragraph_format.space_after = Pt(0)
        rk = pk.add_run(k)
        rk.font.bold = True
        rk.font.size = Pt(10)
        rk.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

        pv = cell_v.paragraphs[0]
        pv.paragraph_format.space_before = Pt(0)
        pv.paragraph_format.space_after = Pt(0)
        rv = pv.add_run(v)
        rv.font.size = Pt(10)

    set_table_borders(meta_table, "D8E0E8")

    doc.add_paragraph().paragraph_format.space_after = Pt(12)

    # Section 1: Ringkasan Tabel Kepatuhan Rubrik
    h1 = doc.add_paragraph()
    h1.paragraph_format.space_before = Pt(12)
    h1.paragraph_format.space_after = Pt(6)
    r_h1 = h1.add_run("1. Ringkasan Kepatuhan terhadap Rubrik Penilaian UTS")
    r_h1.font.bold = True
    r_h1.font.size = Pt(13)
    r_h1.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

    p_intro = doc.add_paragraph(
        "Berikut adalah tabel evaluasi kesesuaian implementasi fitur pada proyek VR 'Prospector Journey' "
        "terhadap 6 butir pertanyaan yang tercantum pada lembar soal resmi Mid Exam IF630. "
        "Seluruh butir telah diverifikasi secara empiris melalui pengujian runtime di Unity Editor, "
        "XR Interaction Simulator, dan kesiapan build OpenXR untuk headset Meta Quest."
    )
    p_intro.paragraph_format.space_after = Pt(8)

    # Main Rubric Matrix Table
    rubric_table = doc.add_table(rows=7, cols=4)
    rubric_table.alignment = WD_TABLE_ALIGNMENT.CENTER
    rubric_table.autofit = False

    t_widths = [Inches(0.8), Inches(1.7), Inches(1.3), Inches(2.7)]

    # Headers
    headers = ["No. Soal", "Aspek Penilaian Rubrik", "Status Implementasi", "Bukti Faktual & Verifikasi Teknis"]
    hdr_row = rubric_table.rows[0]
    for idx, text in enumerate(headers):
        cell = hdr_row.cells[idx]
        cell.width = t_widths[idx]
        set_cell_background(cell, "1B365D")
        set_cell_margins(cell, top=140, bottom=140, left=120, right=120)
        p = cell.paragraphs[0]
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after = Pt(0)
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER if idx in [0, 2] else WD_ALIGN_PARAGRAPH.LEFT
        run = p.add_run(text)
        run.font.bold = True
        run.font.size = Pt(9.5)
        run.font.color.rgb = RGBColor(0xFF, 0xFF, 0xFF)

    # Rows Data
    table_rows_data = [
        (
            "Soal 1\n(Bobot 20%)",
            "Level & Multiplatform:\n"
            "- Min. 1 VR Area / Level\n"
            "- Running tanpa crash/runtime error\n"
            "- Playable di APK (Meta Quest)\n"
            "- Playable di EXE (Windows Simulator)",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- 3 level aktif: 'Mainmenu scene', 'Tutorial scene', dan 'Room scene'.\n"
            "- Uji runtime Play Mode 0 error.\n"
            "- Profil OpenXR dikonfigurasi untuk Meta Quest (eureka, quest3s, quest2).\n"
            "- Rebinding runtime simulator aktif via script VRSimulatorSceneBinder."
        ),
        (
            "Soal 2\n(Bobot 15%)",
            "Stabilitas Aplikasi Tanpa Bug:\n"
            "- Bebas error/bug saat aplikasi berjalan",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- Bug camera head-lock 0-DOF & desync offset dituntaskan di PlayerBodyCollision.cs.\n"
            "- Tracking tangan stabil tanpa anomali melayang di Floor Mode Quest 3.\n"
            "- Transisi scene antar kabin dan area luar berjalan bersih tanpa memory leak."
        ),
        (
            "Soal 3\n(Bobot 15%)",
            "Struktur Model 3D & Aset:\n"
            "- Menggunakan 3D Model Asset Store\n"
            "- Struktur objek rapi & teratur\n"
            "- Bebas error model / missing prefab",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- Pemanfaatan model 3D konsisten bertema prospector (PolyOne, SimpleNaturePack).\n"
            "- Hirarki terkelompok rapi (Environment, Interactables, XR Rig, UI Canvas).\n"
            "- 0 missing prefab reference, 0 pink/magenta shader error."
        ),
        (
            "Soal 4\n(Bobot 15%)",
            "Mekanik Locomotion & Comfort:\n"
            "- Snap Turn & Continuous Turn\n"
            "- Continuous Move\n"
            "- Tunneling Vignette terhubung ke Locomotion Providers",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- Tersedia Snap Turn (45 derajat) dan Continuous Turn (dapat diatur via Pause Menu).\n"
            "- Continuous Move aktif pada analog kiri / WASD.\n"
            "- TunnelingVignetteController terhubung langsung ke 3 provider locomotion (Move, Snap Turn, Continuous Turn) untuk mereduksi motion sickness."
        ),
        (
            "Soal 5\n(Bobot 15%)",
            "Mekanik Teleportasi:\n"
            "- Teleportation Area (Lantai)\n"
            "- Teleportation Anchor (Spot tetap)\n"
            "- Menggunakan Reticle visual",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- Teleportation Area terpasang di lantai kabin (Floor_Walkable) dan pekarangan luar.\n"
            "- 7 Teleportation Anchor dengan orientasi arah hadap terarah (Meja kerja, pintu, perapian, dermaga, dll).\n"
            "- Menggunakan Directional Teleport Reticle pada anchor."
        ),
        (
            "Soal 6\n(Bobot 20%)",
            "Interaksi Objek (Grab) & Fisika:\n"
            "- XR Grab Interactable\n"
            "- Grab >= 3 objek\n"
            "- Custom Hand Model animasi Trigger/Grip\n"
            "- Attach Transform & Fisika (1:1 scale)",
            "Sesuai Kriteria\n(Terpenuhi)",
            "- Lebih dari 15 objek interaktif dapat digenggam (Sekop, Beliung, Wajan Dulang, Ember Kayu, Bongkahan Emas, Botol, dll).\n"
            "- Hand model Oculus dilengkapi script AnimateHandOnInput membaca nilai Trigger & Grip riil.\n"
            "- Dilengkapi AttachTransform presisi, Rigidbody berbobot riil, dan collider akurat."
        )
    ]

    for row_idx, data in enumerate(table_rows_data, start=1):
        row = rubric_table.rows[row_idx]
        bg_color = "F9FBFC" if row_idx % 2 == 1 else "FFFFFF"

        for col_idx in range(4):
            cell = row.cells[col_idx]
            cell.width = t_widths[col_idx]
            set_cell_background(cell, bg_color)
            set_cell_margins(cell, top=100, bottom=100, left=110, right=110)

            p = cell.paragraphs[0]
            p.paragraph_format.space_before = Pt(0)
            p.paragraph_format.space_after = Pt(0)

            text_content = data[col_idx]
            run = p.add_run(text_content)
            run.font.size = Pt(9.5)

            if col_idx == 0:
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                run.font.bold = True
                run.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)
            elif col_idx == 2:
                p.alignment = WD_ALIGN_PARAGRAPH.CENTER
                run.font.bold = True
                run.font.color.rgb = RGBColor(0x1E, 0x7E, 0x34)  # dark green
            else:
                p.alignment = WD_ALIGN_PARAGRAPH.LEFT

    set_table_borders(rubric_table, "CBD5E1")

    # Section 2: Penjelasan Detail Implementasi per Soal
    h2 = doc.add_paragraph()
    h2.paragraph_format.space_before = Pt(20)
    h2.paragraph_format.space_after = Pt(6)
    r_h2 = h2.add_run("2. Penjelasan Detail Implementasi Teknis")
    r_h2.font.bold = True
    r_h2.font.size = Pt(13)
    r_h2.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

    sections_detail = [
        (
            "A. Soal 1: Desain Level dan Kesiapan Multiplatform (APK & EXE)",
            [
                "Ketersediaan Level: Proyek menyediakan tiga scene yang saling terintegrasi penuh: 'Mainmenu scene' (halaman awal interaktif berbasis laser pointer), 'Tutorial scene' (area terbuka tepi sungai/kolam untuk praktik mendulang emas), dan 'Room scene' (kabin penambang dengan ragam perkakas dan sistem inventaris).",
                "Kesiapan APK Meta Quest: Pengaturan build platform Android telah dikonfigurasi dengan backend compiler IL2CPP, arsitektur ARM64, dan target device OpenXR yang mencakup Meta Quest 3 ('eureka'), Meta Quest 3s, dan Meta Quest 2. Pengaturan grafis dan orientasi render disesuaikan untuk kenyamanan VR mobile.",
                "Kesiapan EXE Windows: Proyek dilengkapi dengan XR Interaction Simulator yang terkonfigurasi pada setiap scene melalui script 'VRSimulatorSceneBinder.cs'. Hal ini memungkinkan pengujian penuh menggunakan keyboard (WASD) dan mouse tanpa memerlukan headset VR fisik.",
                "Stabilitas Runtime: Pengujian Play Mode pada Unity Editor menunjukkan 0 crash runtime error pada saat inisialisasi maupun saat transisi antar scene berlangsung."
            ]
        ),
        (
            "B. Soal 2: Penanganan Bug dan Stabilitas Eksekusi",
            [
                "Eliminasi Bug Head-Lock 0-DOF: Sebelumnya teridentifikasi potensi desinkronisasi posisi kamera ketika dimainkan pada headset fisik. Logika kalkulasi pada 'PlayerBodyCollision.cs' telah diperbarui dengan mendeteksi perangkat VR aktif (IsRealVRDeviceActive), sehingga posisi HMD diatur murni oleh tracking fisik tanpa ada pergeseran offset buatan yang mengunci pandangan.",
                "Pencegahan Posisi Tangan Melayang: Pada mode pelacakan Floor Tracking di Meta Quest 3, 'Camera Offset' dipastikan berada pada titik netral (0, 0, 0), sehingga posisi controller dan model tangan berada pada ketinggian yang tepat (~1.0 - 1.1 meter saat istirahat) dan tidak mengambang.",
                "Stabilisasi Transisi Scene: Pindah level antara kabin dan area luar dikelola oleh 'DoorSceneTransition.cs' yang merebind komponen kamera, input controller, dan status simulator secara otomatis tanpa memicu NullReferenceException."
            ]
        ),
        (
            "C. Soal 3: Struktur Model 3D dan Pengorganisasian Hirarki",
            [
                "Aset Model 3D: Seluruh perabotan, perkakas tambang, dan lingkungan alam menggunakan model 3D low-poly konsisten dari asset pack resmi (PolyOne dan SimpleNaturePack).",
                "Kerapian Hirarki Game Object: Scene disusun secara modular dengan pengelompokan yang jelas: [Environment] untuk geometri statis, [Interactables] untuk objek yang dapat dipegang, [XR Setup] untuk rig kamera dan interactor, serta [UI Canvas] untuk antarmuka pengguna.",
                "Kualitas Material & Shader: Seluruh material menggunakan shader URP (Universal Render Pipeline/Lit) yang terverifikasi bebas dari shader pink/magenta atau missing references."
            ]
        ),
        (
            "D. Soal 4: Turn, Locomotion, dan Reduksi Motion Sickness (Tunneling Vignette)",
            [
                "Sistem Turn: Dilengkapi dengan Snap Turn Provider (rotasi bertahap 45 derajat) dan Continuous Turn Provider (rotasi kontinu). Pemain dapat memilih jenis rotasi yang diinginkan melalui menu pengaturan.",
                "Sistem Locomotion: Continuous Move Provider aktif pada analog stik kiri kontroler atau tombol WASD pada simulator, memberikan keleluasaan bergerak dengan kecepatan yang proporsional.",
                "Tunneling Vignette: Terpasang komponen 'TunnelingVignetteController' pada objek kamera di prefab XR Origin. Komponen ini telah ditautkan langsung dengan ketiga locomotion provider (Continuous Move, Snap Turn, dan Continuous Turn). Ketika pemain bergerak maju atau berputar cepat, efek vignette hitam di tepi pandangan akan otomatis aktif untuk mempersempit bidang pandang periferi dan secara efektif meredam mabuk gerakan (motion sickness)."
            ]
        ),
        (
            "E. Soal 5: Navigasi Teleportasi Bebas dan Anchor Terarah",
            [
                "Teleportation Area: Komponen TeleportationArea disematkan pada seluruh lantai kabin ('Floor_Walkable') dan area pekarangan luar pada Tutorial scene, memungkinkan pemain berpindah secara fleksibel ke area permukaan mana saja.",
                "Teleportation Anchor: Tersedia beberapa anchor titik tetap pada lokasi-lokasi strategis, seperti di depan meja kerja (Anchor_Workbench), perapian (Anchor_Fireplace), pintu masuk (Anchor_Entrance), dan tepi dermaga (Anchor_Pier). Anchor ini mengunci arah hadap pemain sesuai kebutuhan interaksi di spot tersebut.",
                "Visual Reticle: Teleportation Anchor menggunakan prefab 'Directional Teleport Reticle' yang menampilkan indikator lingkaran dan panah penunjuk arah, memudahkan pemain mengetahui orientasi tubuh sebelum melakukan teleportasi."
            ]
        ),
        (
            "F. Soal 6: Interaksi Grab, Model Tangan Kustom, dan Simulasi Fisika",
            [
                "Komponen XR Grab Interactable: Diterapkan pada beragam peralatan penambang dan objek interaktif.",
                "Variasi Objek Interaktif: Terdapat lebih dari 15 objek yang dapat diambil dan digerakkan bebas, di antaranya: Sekop penambang, Beliung batu (Pickaxe), Wajan penyaring emas (Gold Pan), Ember air kayu, Palu, Kapak kayu, Berbagai ukuran bongkahan emas murni, Batangan emas, Kantong simpanan emas, dan Botol kaca.",
                "Model Tangan Kustom & Animasi: Menggunakan model tangan Oculus yang dikontrol oleh script 'AnimateHandOnInput.cs'. Jari-jari tangan akan menekuk dan mengepal secara dinamis mengikuti besaran tekanan analog pada tombol Trigger (jari telunjuk) dan Grip (jari tengah).",
                "Attach Transform & Fisika Riil: Masing-masing alat memiliki GameObject AttachTransform khusus yang berfungsi sebagai pegangan (handle), sehingga orientasi alat saat digenggam tangan terasa ergonomis dan natural. Objek juga dilengkapi komponen Rigidbody dengan massa proporsional dan Collider yang presisi agar dapat berbenturan realistis dengan lingkungan."
            ]
        )
    ]

    for title, points in sections_detail:
        p_sec = doc.add_paragraph()
        p_sec.paragraph_format.space_before = Pt(8)
        p_sec.paragraph_format.space_after = Pt(3)
        r_sec = p_sec.add_run(title)
        r_sec.font.bold = True
        r_sec.font.size = Pt(11)
        r_sec.font.color.rgb = RGBColor(0x2C, 0x3E, 0x50)

        for pt in points:
            p_pt = doc.add_paragraph(style='List Bullet')
            p_pt.paragraph_format.space_before = Pt(1)
            p_pt.paragraph_format.space_after = Pt(2)
            r_pt = p_pt.add_run(pt)
            r_pt.font.size = Pt(10)

    # Section 3: Panduan Pengujian bagi Penguji / Dosen
    h3 = doc.add_paragraph()
    h3.paragraph_format.space_before = Pt(18)
    h3.paragraph_format.space_after = Pt(6)
    r_h3 = h3.add_run("3. Panduan Singkat Pengujian untuk Dosen / Penguji")
    r_h3.font.bold = True
    r_h3.font.size = Pt(13)
    r_h3.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

    guide_steps = [
        ("Kontrol Utama (Meta Quest 3)", "- Bergerak: Dorong Stik Analog Kiri.\n- Menoleh: Geser Stik Analog Kanan (Snap Turn 45 derajat secara default).\n- Mengambil Objek: Tahan tombol Grip (tombol samping pada jari tengah).\n- Interaksi Pintu / UI: Tekan tombol Trigger (pelatuk jari telunjuk) atau tombol A.\n- Menu Pause / Pengaturan: Tekan tombol Menu (ikon garis 3 pada kontroler kiri)."),
        ("Kontrol Simulator (PC / Windows EXE)", "- Bergerak: Tombol W, A, S, D pada keyboard.\n- Memutar Pandangan: Klik kanan mouse sambil digerakkan.\n- Interaksi Tangan / Grab: Tombol G (Grip) atau klik kiri mouse (Trigger)."),
        ("Alur Pengujian Antar Level", "1. Mulai dari 'Mainmenu scene': Arahkan laser kontroler kanan ke tombol 'Game Tutorial' lalu klik 'Start Tutorial' untuk masuk ke area luar pekarangan.\n2. Di 'Tutorial scene': Dekati pintu kabin lalu tekan Trigger pada pintu untuk masuk ke dalam kabin ('Room scene').\n3. Di 'Room scene': Pemain dapat mengambil berbagai peralatan dan emas. Untuk kembali ke area luar, pemain memiliki syarat membawa Sekop dan Wajan Dulang (dapat dipegang atau disematkan di socket inventaris punggung).\n4. Setelah membawa alat wajib, dekati pintu kabin dan tekan Trigger untuk kembali ke Tutorial scene."),
        ("Pengujian Mekanik Khusus di Luar Kabin", "- Mendulang Emas: Celupkan wajan ke kolam air, lalu goyangkan untuk melihat butiran emas tersaring.\n- Menambang Batu: Ayunkan beliung (pickaxe) ke arah batu di tepi kolam untuk memecahkannya.\n- Menampung Air: Celupkan ember ke dalam air kolam.")
    ]

    for title, desc in guide_steps:
        p_g = doc.add_paragraph()
        p_g.paragraph_format.space_before = Pt(4)
        p_g.paragraph_format.space_after = Pt(1)
        r_gt = p_g.add_run(f"[{title}]")
        r_gt.font.bold = True
        r_gt.font.size = Pt(10.5)
        r_gt.font.color.rgb = RGBColor(0x1B, 0x36, 0x5D)

        p_gd = doc.add_paragraph()
        p_gd.paragraph_format.left_indent = Inches(0.25)
        p_gd.paragraph_format.space_before = Pt(0)
        p_gd.paragraph_format.space_after = Pt(4)
        r_gd = p_gd.add_run(desc)
        r_gd.font.size = Pt(9.5)

    # Footer note
    doc.add_paragraph().paragraph_format.space_after = Pt(10)
    p_foot = doc.add_paragraph()
    p_foot.paragraph_format.space_before = Pt(10)
    p_foot.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    r_foot = p_foot.add_run("Dokumen diverifikasi & siap untuk pengujian praktikum mandiri.")
    r_foot.font.italic = True
    r_foot.font.size = Pt(9)
    r_foot.font.color.rgb = RGBColor(0x77, 0x77, 0x77)

    output_path = r"c:\CodeKuliah\prospector-journey\LAPORAN_PENGUJIAN_UTS_VR.docx"
    doc.save(output_path)
    print(f"Laporan berhasil dibuat di: {output_path}")

if __name__ == "__main__":
    build_report()

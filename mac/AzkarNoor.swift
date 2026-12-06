// =====================================================================
//  نور الأذكار — Azkar Noor (macOS)
//  نسخة الماك: نفس فكرة ومميزات نسخة ويندوز — بدون إنترنت، بدون جمع بيانات.
//  تُبنى بـ swiftc مباشرة (macOS 12 أو أحدث).
// =====================================================================
import AppKit
import SwiftUI
import QuartzCore
import ServiceManagement

// MARK: - أدوات عامة

struct RGB: Codable, Equatable {
    var r: Double, g: Double, b: Double
    var color: Color { Color(.sRGB, red: r / 255, green: g / 255, blue: b / 255, opacity: 1) }
    func blend(_ o: RGB, _ t: Double) -> RGB { RGB(r: r + (o.r - r) * t, g: g + (o.g - g) * t, b: b + (o.b - b) * t) }
    var luma: Double { (0.299 * r + 0.587 * g + 0.114 * b) / 255 }
}

func C(_ r: Double, _ g: Double, _ b: Double) -> RGB { RGB(r: r, g: g, b: b) }

func clampInt(_ v: Int, _ lo: Int, _ hi: Int) -> Int { min(max(v, lo), hi) }

enum Util {
    static let dayNames = ["الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"]
    static let shortDays = ["أحد", "اثنين", "ثلاثاء", "أربعاء", "خميس", "جمعة", "سبت"]
    static let gregMonths = ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"]
    static let hijriMonths = ["محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة", "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة"]

    static func time(_ minutes: Int) -> String {
        let h = (minutes / 60) % 24, m = minutes % 60
        var h12 = h % 12
        if h12 == 0 { h12 = 12 }
        return String(format: "%d:%02d %@", h12, m, h < 12 ? "ص" : "م")
    }

    static func minuteOf(_ d: Date) -> Int {
        let c = Calendar.current.dateComponents([.hour, .minute], from: d)
        return (c.hour ?? 0) * 60 + (c.minute ?? 0)
    }

    static func weekdayIndex(_ d: Date) -> Int { Calendar.current.component(.weekday, from: d) - 1 }

    static func dateKey(_ d: Date) -> String {
        let c = Calendar(identifier: .gregorian).dateComponents([.year, .month, .day], from: d)
        return String(format: "%04d-%02d-%02d", c.year ?? 0, c.month ?? 0, c.day ?? 0)
    }

    static func when(_ t: Date) -> String {
        let cal = Calendar.current
        if cal.isDateInToday(t) { return "الساعة " + time(minuteOf(t)) }
        if cal.isDateInTomorrow(t) { return "غدًا الساعة " + time(minuteOf(t)) }
        return "يوم " + dayNames[weekdayIndex(t)] + " الساعة " + time(minuteOf(t))
    }

    static func span(_ seconds: TimeInterval) -> String {
        let total = Int(ceil(seconds / 60))
        if total < 1 { return "أقل من دقيقة" }
        if total < 60 { return "\(total) دقيقة" }
        let h = total / 60, m = total % 60
        var hs = h == 1 ? "ساعة" : (h == 2 ? "ساعتين" : "\(h) ساعات")
        if h > 10 { hs = "\(h) ساعة" }
        return m == 0 ? hs : hs + " و\(m) دقيقة"
    }

    // التاريخ الميلادي والهجري (أم القرى) — بدون إنترنت
    static func dateLine() -> String {
        let d = Date()
        let g = Calendar(identifier: .gregorian).dateComponents([.year, .month, .day, .weekday], from: d)
        var line = "\(dayNames[(g.weekday ?? 1) - 1]) \(g.day ?? 1) \(gregMonths[(g.month ?? 1) - 1]) \(g.year ?? 2026)"
        let h = Calendar(identifier: .islamicUmmAlQura).dateComponents([.year, .month, .day], from: d)
        if let dd = h.day, let mm = h.month, let yy = h.year, mm >= 1, mm <= 12 {
            line += "   •   \(dd) \(hijriMonths[mm - 1]) \(yy) هـ"
        }
        return line
    }

    static func stripTashkeel(_ s: String) -> String {
        var out = String.UnicodeScalarView()
        for u in s.unicodeScalars {
            let v = u.value
            if (0x064B...0x065F).contains(v) || v == 0x0670 || (0x0610...0x061A).contains(v) || (0x06D6...0x06ED).contains(v) { continue }
            out.append(u)
        }
        return String(out)
    }

    static func clean(_ s: String, _ maxLen: Int) -> String {
        let t = s.replacingOccurrences(of: "\n", with: " ").replacingOccurrences(of: "\t", with: " ").trimmingCharacters(in: .whitespaces)
        return String(t.prefix(maxLen))
    }
}

// MARK: - الثيمات والألوان

struct ThemeDef {
    let name: String
    let bg, side, card, cardHi, input, border, text, muted, gold: RGB
    let light: Bool
}

let THEMES: [ThemeDef] = [
    ThemeDef(name: "زمردي داكن", bg: C(13, 21, 18), side: C(9, 15, 13), card: C(21, 33, 28), cardHi: C(28, 44, 37), input: C(31, 48, 41), border: C(44, 64, 55), text: C(236, 243, 239), muted: C(143, 168, 157), gold: C(214, 178, 74), light: false),
    ThemeDef(name: "ليلي أزرق", bg: C(12, 17, 28), side: C(8, 12, 21), card: C(20, 27, 42), cardHi: C(28, 37, 56), input: C(31, 41, 61), border: C(45, 57, 82), text: C(234, 239, 248), muted: C(140, 152, 176), gold: C(214, 178, 74), light: false),
    ThemeDef(name: "فحمي أسود", bg: C(14, 14, 16), side: C(8, 8, 9), card: C(24, 24, 27), cardHi: C(33, 33, 37), input: C(38, 38, 43), border: C(54, 54, 60), text: C(240, 240, 242), muted: C(150, 150, 158), gold: C(214, 178, 74), light: false),
    ThemeDef(name: "عاجي فاتح", bg: C(243, 239, 230), side: C(233, 227, 213), card: C(255, 253, 248), cardHi: C(246, 240, 227), input: C(250, 247, 240), border: C(221, 211, 190), text: C(33, 40, 36), muted: C(105, 114, 106), gold: C(168, 130, 38), light: true),
    ThemeDef(name: "بنفسجي ملكي", bg: C(19, 15, 30), side: C(13, 10, 22), card: C(29, 23, 45), cardHi: C(38, 30, 60), input: C(42, 34, 64), border: C(60, 49, 88), text: C(240, 236, 248), muted: C(158, 148, 184), gold: C(214, 178, 74), light: false),
    ThemeDef(name: "عنّابي داكن", bg: C(26, 13, 17), side: C(19, 9, 12), card: C(38, 20, 26), cardHi: C(50, 27, 34), input: C(55, 30, 38), border: C(78, 44, 54), text: C(246, 236, 238), muted: C(180, 150, 156), gold: C(222, 184, 90), light: false),
    ThemeDef(name: "فيروزي عميق", bg: C(10, 22, 24), side: C(7, 16, 18), card: C(17, 34, 37), cardHi: C(24, 46, 50), input: C(27, 51, 55), border: C(40, 70, 75), text: C(232, 244, 244), muted: C(136, 170, 170), gold: C(214, 178, 74), light: false),
    ThemeDef(name: "رملي دافئ", bg: C(240, 232, 218), side: C(229, 218, 199), card: C(250, 245, 236), cardHi: C(240, 231, 214), input: C(246, 240, 229), border: C(214, 198, 170), text: C(52, 40, 28), muted: C(122, 105, 86), gold: C(160, 118, 40), light: true),
    ThemeDef(name: "أبيض ثلجي", bg: C(244, 246, 248), side: C(233, 237, 241), card: C(255, 255, 255), cardHi: C(240, 244, 247), input: C(247, 249, 251), border: C(220, 226, 232), text: C(28, 34, 40), muted: C(104, 114, 124), gold: C(176, 136, 42), light: true),
]

let ACCENT_NAMES = ["زمردي", "ذهبي", "فيروزي", "بنفسجي", "وردي هادئ", "عنبري", "سماوي", "مرجاني", "ليموني"]
let ACCENTS: [RGB] = [C(61, 214, 148), C(214, 178, 74), C(64, 196, 204), C(160, 140, 240), C(232, 130, 160), C(240, 150, 70), C(90, 170, 255), C(255, 122, 104), C(184, 214, 72)]

struct Th {
    let d: ThemeDef
    let accent: RGB

    static func make(_ theme: Int, _ acc: Int) -> Th {
        let td = THEMES[clampInt(theme, 0, THEMES.count - 1)]
        var a = ACCENTS[clampInt(acc, 0, ACCENTS.count - 1)]
        if td.light { a = a.blend(C(0, 0, 0), 0.28) }
        return Th(d: td, accent: a)
    }

    var bg: Color { d.bg.color }
    var side: Color { d.side.color }
    var card: Color { d.card.color }
    var cardHi: Color { d.cardHi.color }
    var input: Color { d.input.color }
    var border: Color { d.border.color }
    var text: Color { d.text.color }
    var muted: Color { d.muted.color }
    var gold: Color { d.gold.color }
    var acc: Color { accent.color }
    var ink: Color { accent.luma > 0.55 ? C(8, 18, 14).color : Color.white }
    var light: Bool { d.light }
    func mixCard(_ t: Double) -> Color { d.card.blend(accent, t).color }
}

// خطوط الذكر (موجودة مع الماك)
let DHIKR_FONTS = ["Geeza Pro", "Al Nile", "Damascus", "Mishafi"]
let DHIKR_FONT_NAMES = ["Geeza Pro — واضح (موصى به)", "Al Nile — نسخ أنيق", "Damascus — حديث", "Mishafi — مصحفي"]
let DHIKR_FONT_SCALE: [CGFloat] = [1.0, 1.0, 1.0, 1.25]

func dhikrNSFont(_ choice: Int, _ size: CGFloat) -> NSFont {
    let i = clampInt(choice, 0, DHIKR_FONTS.count - 1)
    if let f = NSFont(name: DHIKR_FONTS[i], size: size * DHIKR_FONT_SCALE[i]) { return f }
    return NSFont.systemFont(ofSize: size, weight: .semibold)
}

// MARK: - الإعدادات

struct AppSettings: Codable {
    var intervalMin = 30
    var startMin = 480
    var endMin = 1320
    var days: [Bool] = [true, true, true, true, true, true, true] // الأحد = 0
    var quiet1On = false
    var quiet1From = 450
    var quiet1To = 780
    var quiet2On = false
    var quiet2From = 1380
    var quiet2To = 420
    var deferWhenLocked = true
    var randomOrder = true
    var morningOn = true
    var morningMin = 420
    var eveningOn = true
    var eveningMin = 1020

    var durationSec = 15
    var stayUntilClosed = false
    var position = 0
    var fontSize = 1
    var showSource = true
    var showVirtue = true
    var showTashkeel = true
    var sound = 1
    var volume = 60
    var themeIndex = 0
    var accent = 0
    var popupStyle = 0
    var dhikrFont = 0
    var popupThemeMode = 0
    var popupTheme = 0
    var popupAccent = 0

    var disabled: [String] = []
    var pauseUntil: Double = 0
    var statsDate = ""
    var todayCount = 0
    var totalCount = 0
    var streak = 0
    var seqIndex = 0
    var history: [String: Int] = [:]
    var shownDate = ""
    var shownToday: [Int] = []
    var trayHintShown = false

    static let intervals = [5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240]

    mutating func validate() {
        var best = AppSettings.intervals[0]
        for iv in AppSettings.intervals where abs(iv - intervalMin) < abs(best - intervalMin) { best = iv }
        intervalMin = best
        func snap(_ v: Int) -> Int { (clampInt(v, 0, 1439) / 15) * 15 }
        startMin = snap(startMin); endMin = snap(endMin)
        quiet1From = snap(quiet1From); quiet1To = snap(quiet1To)
        quiet2From = snap(quiet2From); quiet2To = snap(quiet2To)
        morningMin = snap(morningMin); eveningMin = snap(eveningMin)
        if days.count != 7 { days = [true, true, true, true, true, true, true] }
        durationSec = clampInt(durationSec, 3, 600)
        position = clampInt(position, 0, 5)
        fontSize = clampInt(fontSize, 0, 3)
        sound = clampInt(sound, 0, 3)
        volume = clampInt((volume / 20) * 20, 20, 100)
        themeIndex = clampInt(themeIndex, 0, THEMES.count - 1)
        accent = clampInt(accent, 0, ACCENTS.count - 1)
        popupStyle = clampInt(popupStyle, 0, 2)
        dhikrFont = clampInt(dhikrFont, 0, DHIKR_FONTS.count - 1)
        popupThemeMode = clampInt(popupThemeMode, 0, 1)
        popupTheme = clampInt(popupTheme, 0, THEMES.count - 1)
        popupAccent = clampInt(popupAccent, 0, ACCENTS.count - 1)
        if pauseUntil > Date().addingTimeInterval(14 * 86400).timeIntervalSince1970 { pauseUntil = 0 }
    }
}

enum Store {
    static var dir: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Library/Application Support")
        let d = base.appendingPathComponent("AzkarNoor", isDirectory: true)
        try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        return d
    }
    static var settingsURL: URL { dir.appendingPathComponent("settings.json") }
    static var customURL: URL { dir.appendingPathComponent("custom_adhkar.json") }

    // تحميل مرن: أي مفتاح ناقص بياخد القيمة الافتراضية (علشان التحديثات الجاية)
    static func loadSettings() -> AppSettings {
        var result = AppSettings()
        if let data = try? Data(contentsOf: settingsURL),
           let saved = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
           let defData = try? JSONEncoder().encode(AppSettings()),
           var base = try? JSONSerialization.jsonObject(with: defData) as? [String: Any] {
            for (k, v) in saved { base[k] = v }
            if let merged = try? JSONSerialization.data(withJSONObject: base),
               let s = try? JSONDecoder().decode(AppSettings.self, from: merged) {
                result = s
            }
        }
        result.validate()
        return result
    }

    static func save(_ s: AppSettings) {
        if let data = try? JSONEncoder().encode(s) { try? data.write(to: settingsURL, options: .atomic) }
    }

    static func loadCustom() -> [CustomDhikr] {
        guard let data = try? Data(contentsOf: customURL),
              let list = try? JSONDecoder().decode([CustomDhikr].self, from: data) else { return [] }
        return Array(list.prefix(500))
    }

    static func saveCustom(_ list: [CustomDhikr]) {
        if let data = try? JSONEncoder().encode(list) { try? data.write(to: customURL, options: .atomic) }
    }
}

// MARK: - الأذكار

struct CustomDhikr: Codable, Identifiable, Equatable {
    var id = UUID().uuidString
    var text: String
    var source: String
    var enabled = true
}

struct Dhikr: Identifiable, Equatable {
    let id: String
    let text: String
    let source: String
    let virtue: String
    let custom: Bool
    var enabled: Bool
}

let BUILTIN: [(String, String, String, String)] = [
    ("b01", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ، سُبْحَانَ اللَّهِ الْعَظِيمِ", "متفق عليه", "كلمتان خفيفتان على اللسان، ثقيلتان في الميزان، حبيبتان إلى الرحمن"),
    ("b02", "لَا إِلَهَ إِلَّا اللَّهُ وَحْدَهُ لَا شَرِيكَ لَهُ، لَهُ الْمُلْكُ وَلَهُ الْحَمْدُ، وَهُوَ عَلَى كُلِّ شَيْءٍ قَدِيرٌ", "متفق عليه", "من قالها مئة مرة في يوم كانت له عدل عشر رقاب، وكُتبت له مئة حسنة، ومُحيت عنه مئة سيئة"),
    ("b03", "سُبْحَانَ اللَّهِ، وَالْحَمْدُ لِلَّهِ، وَلَا إِلَهَ إِلَّا اللَّهُ، وَاللَّهُ أَكْبَرُ", "رواه مسلم", "أحب الكلام إلى الله أربع، لا يضرك بأيهن بدأت"),
    ("b04", "لَا حَوْلَ وَلَا قُوَّةَ إِلَّا بِاللَّهِ", "متفق عليه", "كنز من كنوز الجنة"),
    ("b05", "أَسْتَغْفِرُ اللَّهَ وَأَتُوبُ إِلَيْهِ", "رواه البخاري", "كان النبي ﷺ يستغفر الله ويتوب إليه في اليوم أكثر من سبعين مرة"),
    ("b06", "اللَّهُمَّ صَلِّ وَسَلِّمْ عَلَى نَبِيِّنَا مُحَمَّدٍ", "الصلاة على النبي ﷺ", "قال ﷺ: «من صلى عليّ واحدة صلى الله عليه عشرًا» (رواه مسلم)"),
    ("b07", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ", "متفق عليه", "من قالها في يوم مئة مرة حُطّت خطاياه وإن كانت مثل زبد البحر"),
    ("b08", "الْحَمْدُ لِلَّهِ", "رواه مسلم", "والحمد لله تملأ الميزان"),
    ("b09", "اللَّهُمَّ إِنِّي أَسْأَلُكَ الْعَافِيَةَ فِي الدُّنْيَا وَالْآخِرَةِ", "رواه أبو داود وابن ماجه", "لم يكن النبي ﷺ يدع هذه الدعوات حين يمسي وحين يصبح"),
    ("b10", "رَبَّنَا آتِنَا فِي الدُّنْيَا حَسَنَةً وَفِي الْآخِرَةِ حَسَنَةً وَقِنَا عَذَابَ النَّارِ", "سورة البقرة: 201", "كان أكثر دعاء النبي ﷺ (متفق عليه)"),
    ("b11", "لَا إِلَهَ إِلَّا أَنْتَ سُبْحَانَكَ إِنِّي كُنْتُ مِنَ الظَّالِمِينَ", "سورة الأنبياء: 87", "دعوة ذي النون، لم يدعُ بها مسلم في شيء قط إلا استجاب الله له (رواه الترمذي)"),
    ("b12", "يَا حَيُّ يَا قَيُّومُ بِرَحْمَتِكَ أَسْتَغِيثُ", "رواه الترمذي", "كان النبي ﷺ إذا كربه أمر قال ذلك"),
    ("b13", "حَسْبِيَ اللَّهُ لَا إِلَهَ إِلَّا هُوَ عَلَيْهِ تَوَكَّلْتُ وَهُوَ رَبُّ الْعَرْشِ الْعَظِيمِ", "سورة التوبة: 129", ""),
    ("b14", "اللَّهُمَّ أَعِنِّي عَلَى ذِكْرِكَ وَشُكْرِكَ وَحُسْنِ عِبَادَتِكَ", "رواه أبو داود والنسائي", "وصية النبي ﷺ لمعاذ بن جبل رضي الله عنه"),
    ("b15", "سُبْحَانَ اللَّهِ وَبِحَمْدِهِ، عَدَدَ خَلْقِهِ، وَرِضَا نَفْسِهِ، وَزِنَةَ عَرْشِهِ، وَمِدَادَ كَلِمَاتِهِ", "رواه مسلم", ""),
    ("b16", "اللَّهُمَّ إِنَّكَ عَفُوٌّ تُحِبُّ الْعَفْوَ فَاعْفُ عَنِّي", "رواه الترمذي وابن ماجه", "علّمه النبي ﷺ لعائشة رضي الله عنها لتدعو به في ليلة القدر"),
    ("b17", "رَبِّ زِدْنِي عِلْمًا", "سورة طه: 114", ""),
    ("b18", "رَبِّ اشْرَحْ لِي صَدْرِي، وَيَسِّرْ لِي أَمْرِي", "سورة طه: 25-26", ""),
    ("b19", "لَا إِلَهَ إِلَّا اللَّهُ", "رواه الترمذي", "أفضل الذكر لا إله إلا الله"),
    ("b20", "سُبْحَانَ اللَّهِ الْعَظِيمِ وَبِحَمْدِهِ", "رواه الترمذي", "من قالها غُرست له نخلة في الجنة"),
    ("b21", "رَضِيتُ بِاللَّهِ رَبًّا، وَبِالْإِسْلَامِ دِينًا، وَبِمُحَمَّدٍ ﷺ نَبِيًّا", "رواه أبو داود", "من قالها حين يصبح وحين يمسي كان حقًا على الله أن يرضيه يوم القيامة"),
    ("b22", "اللَّهُمَّ إِنِّي أَعُوذُ بِكَ مِنَ الْهَمِّ وَالْحَزَنِ، وَالْعَجْزِ وَالْكَسَلِ", "رواه البخاري", ""),
    ("b23", "رَبِّ اغْفِرْ لِي وَتُبْ عَلَيَّ إِنَّكَ أَنْتَ التَّوَّابُ الرَّحِيمُ", "رواه أبو داود والترمذي", "كان الصحابة يعدّونها للنبي ﷺ في المجلس الواحد مئة مرة"),
]

struct PopupData {
    var title = "ذِكْر"
    var text = ""
    var source = ""
    var virtue = ""
    var special = false
    var plain = false
}

// MARK: - الأصوات (بتتولد جوه البرنامج)

enum Sounds {
    static let names = ["بدون صوت", "جرس هادئ", "نغمتان لطيفتان", "صوت الماك"]
    static var current: NSSound?

    static func play(_ kind: Int, _ volume: Int) {
        if kind <= 0 { return }
        if kind == 3 { NSSound(named: NSSound.Name("Glass"))?.play(); return }
        current?.stop()
        let snd = NSSound(data: chime(kind, volume))
        current = snd
        snd?.play()
    }

    static func chime(_ kind: Int, _ volume: Int) -> Data {
        let rate = 22050
        let dur = kind == 1 ? 1.5 : 1.3
        let n = Int(Double(rate) * dur)
        let amp = 0.5 * Double(max(0, min(100, volume))) / 100.0 * 32767.0 / 1.6
        var data = Data()
        func u32(_ v: UInt32) { var x = v.littleEndian; withUnsafeBytes(of: &x) { data.append(contentsOf: $0) } }
        func u16(_ v: UInt16) { var x = v.littleEndian; withUnsafeBytes(of: &x) { data.append(contentsOf: $0) } }
        data.append(contentsOf: Array("RIFF".utf8)); u32(UInt32(36 + n * 2)); data.append(contentsOf: Array("WAVE".utf8))
        data.append(contentsOf: Array("fmt ".utf8)); u32(16); u16(1); u16(1); u32(UInt32(rate)); u32(UInt32(rate * 2)); u16(2); u16(16)
        data.append(contentsOf: Array("data".utf8)); u32(UInt32(n * 2))
        for i in 0..<n {
            let t = Double(i) / Double(rate)
            var v: Double
            if kind == 1 {
                v = (sin(2 * .pi * 880 * t) + 0.35 * sin(2 * .pi * 1760 * t) + 0.2 * sin(2 * .pi * 1320 * t)) * exp(-3.0 * t)
            } else {
                v = sin(2 * .pi * 659.25 * t) * exp(-5.0 * t)
                let t2 = t - 0.36
                if t2 > 0 { v += sin(2 * .pi * 987.77 * t2) * exp(-4.0 * t2) }
            }
            v *= min(1.0, t / 0.01)
            let s = Int16(clamping: Int(v * amp))
            var x = s.littleEndian
            withUnsafeBytes(of: &x) { data.append(contentsOf: $0) }
        }
        return data
    }
}

// MARK: - الموديل والجدولة

final class AppModel: ObservableObject {
    @Published var s: AppSettings {
        didSet {
            Store.save(s)
            recomputeTimes()
            onThemeChange?()
        }
    }
    @Published var customs: [CustomDhikr] { didSet { Store.saveCustom(customs) } }
    @Published var nextRegular: Date?
    @Published var nextSpecial: Date?
    @Published var tickCount = 0

    var specialKind = 0
    var pending = false
    var pendingSlot = 0
    var lastId = ""
    var isLocked = false
    var onThemeChange: (() -> Void)?
    var showPopup: ((PopupData) -> Void)?
    private var timer: Timer?

    init() {
        s = Store.loadSettings()
        customs = Store.loadCustom()
        recomputeTimes()
    }

    var th: Th { Th.make(s.themeIndex, s.accent) }
    var popupTh: Th { s.popupThemeMode == 1 ? Th.make(s.popupTheme, s.popupAccent) : th }

    func start() {
        let t = Timer(timeInterval: 15, repeats: true) { [weak self] _ in self?.tick() }
        RunLoop.main.add(t, forMode: .common)
        timer = t
        let dnc = DistributedNotificationCenter.default()
        dnc.addObserver(forName: NSNotification.Name("com.apple.screenIsLocked"), object: nil, queue: .main) { [weak self] _ in self?.isLocked = true }
        dnc.addObserver(forName: NSNotification.Name("com.apple.screenIsUnlocked"), object: nil, queue: .main) { [weak self] _ in
            self?.isLocked = false
            self?.tick()
        }
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { [weak self] _ in
            self?.recomputeTimes()
        }
    }

    // ---------- الأذكار ----------
    var allDhikr: [Dhikr] {
        var list = BUILTIN.map { Dhikr(id: $0.0, text: $0.1, source: $0.2, virtue: $0.3, custom: false, enabled: !s.disabled.contains($0.0)) }
        for c in customs { list.append(Dhikr(id: c.id, text: c.text, source: c.source, virtue: "", custom: true, enabled: c.enabled)) }
        return list
    }

    func toggle(_ d: Dhikr) {
        if d.custom {
            if let i = customs.firstIndex(where: { $0.id == d.id }) { customs[i].enabled.toggle() }
        } else if let i = s.disabled.firstIndex(of: d.id) {
            s.disabled.remove(at: i)
        } else {
            s.disabled.append(d.id)
        }
    }

    func enableAll() {
        s.disabled = []
        for i in customs.indices { customs[i].enabled = true }
    }

    // ---------- الحالة ----------
    var isPaused: Bool { s.pauseUntil > Date().timeIntervalSince1970 }

    var todayCount: Int { s.statsDate == Util.dateKey(Date()) ? s.todayCount : 0 }

    var streakDays: Int {
        let t = Util.dateKey(Date())
        let y = Util.dateKey(Date().addingTimeInterval(-86400))
        return (s.statsDate == t || s.statsDate == y) ? s.streak : 0
    }

    var nextAny: Date? {
        switch (nextRegular, nextSpecial) {
        case let (a?, b?): return min(a, b)
        case let (a?, nil): return a
        case let (nil, b?): return b
        default: return nil
        }
    }

    func describe() -> (String, String) {
        if isPaused { return ("متوقف مؤقتًا", "سيعود التذكير " + Util.when(Date(timeIntervalSince1970: s.pauseUntil))) }
        guard let t = nextAny else { return ("—", "لا توجد تذكيرات قادمة — يُرجى مراجعة المواعيد والأيام") }
        return (Util.time(Util.minuteOf(t)), "بعد " + Util.span(t.timeIntervalSinceNow))
    }

    func nextChip() -> String {
        guard let t = nextAny else { return "لا يوجد" }
        let mins = Int(ceil(t.timeIntervalSinceNow / 60))
        if mins < 1 { return "الآن" }
        if mins < 60 { return "بعد \(mins) د" }
        if mins < 1440 { return "بعد \(mins / 60) س" + (mins % 60 > 0 ? " \(mins % 60) د" : "") }
        return "بعد \(mins / 1440) يوم"
    }

    func nextLabel() -> String {
        guard let t = nextAny else { return "يُرجى مراجعة المواعيد" }
        let isSpecial: Bool = {
            if let sp = nextSpecial, let r = nextRegular { return sp < r }
            return nextSpecial != nil && nextRegular == nil
        }()
        let kind = isSpecial ? (specialKind == 1 ? "أذكار الصباح" : "أذكار المساء") : "ذكر"
        let cal = Calendar.current
        let day = cal.isDateInToday(t) ? "اليوم" : (cal.isDateInTomorrow(t) ? "غدًا" : Util.dayNames[Util.weekdayIndex(t)])
        return kind + " • " + day
    }

    // ---------- الجدولة ----------
    func inRange(_ m: Int, _ from: Int, _ to: Int) -> Bool {
        if from == to { return false }
        if from < to { return m >= from && m < to }
        return m >= from || m < to
    }

    func inQuiet(_ m: Int) -> Bool {
        (s.quiet1On && inRange(m, s.quiet1From, s.quiet1To)) || (s.quiet2On && inRange(m, s.quiet2From, s.quiet2To))
    }

    func computeNextRegular(from: Date) -> Date? {
        let iv = max(5, s.intervalMin)
        let end = s.endMin > s.startMin ? s.endMin : 1439
        let cal = Calendar.current
        let today = cal.startOfDay(for: from)
        for d in 0..<9 {
            guard let day = cal.date(byAdding: .day, value: d, to: today) else { continue }
            if !s.days[Util.weekdayIndex(day)] { continue }
            var m = s.startMin
            while m <= end {
                let t = day.addingTimeInterval(Double(m) * 60)
                if t > from && t.timeIntervalSince1970 >= s.pauseUntil && !inQuiet(m) { return t }
                m += iv
            }
        }
        return nil
    }

    func computeNextSpecial(from: Date) -> (Date?, Int) {
        var best: Date? = nil
        var kind = 0
        let cal = Calendar.current
        let today = cal.startOfDay(for: from)
        for d in 0..<3 {
            guard let day = cal.date(byAdding: .day, value: d, to: today) else { continue }
            if s.morningOn {
                let t = day.addingTimeInterval(Double(s.morningMin) * 60)
                if t > from && t.timeIntervalSince1970 >= s.pauseUntil && (best == nil || t < best!) { best = t; kind = 1 }
            }
            if s.eveningOn {
                let t = day.addingTimeInterval(Double(s.eveningMin) * 60)
                if t > from && t.timeIntervalSince1970 >= s.pauseUntil && (best == nil || t < best!) { best = t; kind = 2 }
            }
        }
        return (best, kind)
    }

    func recomputeTimes() {
        let now = Date()
        nextRegular = computeNextRegular(from: now)
        let sp = computeNextSpecial(from: now)
        nextSpecial = sp.0
        specialKind = sp.1
    }

    func tick() {
        let now = Date()
        var shownSpecial = false
        if let ns = nextSpecial, ns <= now {
            if now.timeIntervalSince(ns) <= 1800 && !isPaused { showSpecial(specialKind); shownSpecial = true }
            let sp = computeNextSpecial(from: now)
            nextSpecial = sp.0
            specialKind = sp.1
        }
        let regularDue = nextRegular.map { $0 <= now } ?? false
        if pending || regularDue {
            let fresh = nextRegular.map { now.timeIntervalSince($0) <= 600 } ?? false
            if (pending || fresh) && !shownSpecial && !isPaused {
                let slot = pending ? pendingSlot : (nextRegular.map { Util.minuteOf($0) } ?? 0)
                if s.deferWhenLocked && isLocked {
                    pending = true
                    pendingSlot = slot
                } else {
                    pending = false
                    markShownAndCount(slot)
                    showDhikr(scheduled: true)
                }
            } else {
                pending = false
            }
            if let nr = nextRegular, nr <= now { nextRegular = computeNextRegular(from: now) }
        }
        tickCount += 1
    }

    func pauseFor(_ minutes: Int) { s.pauseUntil = Date().addingTimeInterval(Double(minutes) * 60).timeIntervalSince1970 }

    func pauseUntilTomorrow() {
        let cal = Calendar.current
        if let tomorrow = cal.date(byAdding: .day, value: 1, to: cal.startOfDay(for: Date())) {
            s.pauseUntil = tomorrow.addingTimeInterval(Double(s.startMin) * 60).timeIntervalSince1970
        }
    }

    func resume() { s.pauseUntil = 0 }

    // ---------- العرض ----------
    func pick() -> Dhikr? {
        let list = allDhikr.filter { $0.enabled }
        if list.isEmpty { return nil }
        var p: Dhikr
        if s.randomOrder {
            var i = Int.random(in: 0..<list.count)
            if list.count > 1 && list[i].id == lastId { i = (i + 1 + Int.random(in: 0..<(list.count - 1))) % list.count }
            p = list[i]
        } else {
            let i = s.seqIndex % list.count
            p = list[i]
            s.seqIndex = (i + 1) % list.count
        }
        lastId = p.id
        return p
    }

    func showDhikr(scheduled: Bool) {
        var d = PopupData()
        if let dh = pick() {
            d.text = dh.text; d.source = dh.source; d.virtue = dh.virtue
        } else {
            d.title = "تنبيه"; d.text = "لا توجد أذكار مفعّلة. يمكن تفعيلها من «مكتبة الأذكار»."; d.plain = true
        }
        showPopup?(d)
    }

    func showSpecial(_ kind: Int) {
        var d = PopupData()
        if kind == 1 {
            d.title = "أذكار الصباح"; d.text = "حان وقت أذكار الصباح"; d.virtue = "«فَاذْكُرُونِي أَذْكُرْكُمْ» — سورة البقرة: 152"
        } else {
            d.title = "أذكار المساء"; d.text = "حان وقت أذكار المساء"; d.virtue = "«أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ» — سورة الرعد: 28"
        }
        d.special = true
        showPopup?(d)
    }

    func markShownAndCount(_ slot: Int) {
        var st = s
        let today = Util.dateKey(Date())
        if st.shownDate != today { st.shownDate = today; st.shownToday = [] }
        if !st.shownToday.contains(slot) { st.shownToday.append(slot) }
        if st.statsDate != today {
            let yesterday = Util.dateKey(Date().addingTimeInterval(-86400))
            st.streak = (st.statsDate == yesterday && st.todayCount > 0) ? st.streak + 1 : 1
            st.statsDate = today
            st.todayCount = 0
        }
        st.todayCount += 1
        st.totalCount += 1
        st.history[today] = st.todayCount
        // نحتفظ بآخر 31 يوم بس
        let keep = Set((0...30).map { Util.dateKey(Date().addingTimeInterval(Double(-$0) * 86400)) })
        st.history = st.history.filter { keep.contains($0.key) }
        s = st
    }

    func resetStats() {
        var st = s
        st.statsDate = ""; st.todayCount = 0; st.totalCount = 0; st.streak = 0; st.history = [:]; st.shownToday = []; st.shownDate = ""
        s = st
    }

    func resetSettings() {
        var d = AppSettings()
        d.statsDate = s.statsDate; d.todayCount = s.todayCount; d.totalCount = s.totalCount
        d.streak = s.streak; d.history = s.history; d.shownDate = s.shownDate; d.shownToday = s.shownToday
        d.trayHintShown = true
        s = d
    }

    // ---------- بيانات اللوحة ----------
    func slotsToday() -> [Int] {
        if !s.days[Util.weekdayIndex(Date())] { return [] }
        let iv = max(5, s.intervalMin)
        let end = s.endMin > s.startMin ? s.endMin : 1439
        var list: [Int] = []
        var m = s.startMin
        while m <= end { if !inQuiet(m) { list.append(m) }; m += iv }
        return list
    }

    func shownSlots() -> Set<Int> { s.shownDate == Util.dateKey(Date()) ? Set(s.shownToday) : [] }

    func last7() -> [Int] {
        (0..<7).map { i -> Int in
            if i == 6 { return todayCount }
            let key = Util.dateKey(Date().addingTimeInterval(Double(i - 6) * 86400))
            return s.history[key] ?? 0
        }
    }
}

// MARK: - زخرفة إسلامية

func starPath(cx: CGFloat, cy: CGFloat, r: CGFloat, points: Int, inner: CGFloat) -> Path {
    var p = Path()
    let n = points * 2
    for i in 0..<n {
        let ang = Double.pi * 2 * Double(i) / Double(n) - Double.pi / 2
        let rr = i % 2 == 0 ? r : r * inner
        let pt = CGPoint(x: cx + CGFloat(cos(ang)) * rr, y: cy + CGFloat(sin(ang)) * rr)
        if i == 0 { p.move(to: pt) } else { p.addLine(to: pt) }
    }
    p.closeSubpath()
    return p
}

struct PatternView: View {
    let color: Color
    let cell: CGFloat
    var body: some View {
        Canvas { ctx, size in
            var y: CGFloat = -cell
            while y < size.height + cell {
                var x: CGFloat = -cell
                while x < size.width + cell {
                    let cx = x + cell / 2, cy = y + cell / 2
                    ctx.stroke(starPath(cx: cx, cy: cy, r: cell * 0.32, points: 8, inner: 0.6), with: .color(color), lineWidth: 1)
                    let d = cell * 0.09
                    var dm = Path()
                    dm.move(to: CGPoint(x: x, y: y - d)); dm.addLine(to: CGPoint(x: x + d, y: y))
                    dm.addLine(to: CGPoint(x: x, y: y + d)); dm.addLine(to: CGPoint(x: x - d, y: y)); dm.closeSubpath()
                    ctx.stroke(dm, with: .color(color), lineWidth: 1)
                    x += cell
                }
                y += cell
            }
        }
        .allowsHitTesting(false)
    }
}

struct CrescentIcon: View {
    let size: CGFloat
    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: size * 0.22)
                .fill(LinearGradient(colors: [C(20, 62, 48).color, C(9, 30, 24).color], startPoint: .top, endPoint: .bottom))
            Image(systemName: "moon.stars.fill")
                .font(.system(size: size * 0.52, weight: .regular))
                .foregroundColor(C(218, 182, 80).color)
        }
        .frame(width: size, height: size)
    }
}

// MARK: - الإشعار

final class PopupState: ObservableObject {
    @Published var elapsed: Double = 0
    @Published var hovering = false
    var total: Double = 15
}

func balancedWidth(_ text: String, font: NSFont, maxW: CGFloat) -> CGFloat {
    let attr = NSAttributedString(string: text, attributes: [.font: font])
    func h(_ w: CGFloat) -> CGFloat {
        attr.boundingRect(with: NSSize(width: w, height: 10000), options: [.usesLineFragmentOrigin, .usesFontLeading]).height
    }
    let full = h(maxW)
    var lo = maxW / 3, hi = maxW
    while hi - lo > 3 {
        let mid = (lo + hi) / 2
        if h(mid) <= full + 0.5 { hi = mid } else { lo = mid }
    }
    return min(maxW, ceil(hi) + 10)
}

struct PopupView: View {
    let d: PopupData
    let s: AppSettings
    let th: Th
    @ObservedObject var st: PopupState
    let onClose: () -> Void

    var style: Int { s.popupStyle }

    var text: String { s.showTashkeel ? d.text : Util.stripTashkeel(d.text) }
    var source: String { (style == 2) ? "" : ((s.showSource || d.special) ? d.source : "") }
    var virtue: String {
        if style != 0 { return "" }
        let v = (s.showVirtue || d.special) ? d.virtue : ""
        return s.showTashkeel ? v : Util.stripTashkeel(v)
    }

    var nsFont: NSFont {
        let cardSizes: [CGFloat] = [17, 20, 25, 31]
        let slimSizes: [CGFloat] = [15, 17, 20, 23]
        if d.plain { return NSFont.systemFont(ofSize: 15, weight: .medium) }
        let size = style == 2 ? slimSizes[clampInt(s.fontSize, 0, 3)] : cardSizes[clampInt(s.fontSize, 0, 3)]
        return dhikrNSFont(s.dhikrFont, size)
    }

    var progress: Double { s.stayUntilClosed ? 1 : max(0, 1 - st.elapsed / max(0.1, st.total)) }

    var closeButton: some View {
        Button(action: onClose) {
            Image(systemName: "xmark")
                .font(.system(size: 11, weight: .semibold))
                .foregroundColor(th.muted)
                .frame(width: 24, height: 24)
                .background(Circle().fill(th.text.opacity(0.06)))
        }
        .buttonStyle(.plain)
    }

    var cardWidth: CGFloat { style == 0 ? 470 : 400 }

    var body: some View {
        Group {
            if style == 2 { slim } else { cardBody }
        }
        .onHover { st.hovering = $0 }
    }

    var bgView: some View {
        ZStack {
            LinearGradient(colors: [th.d.bg.blend(th.accent, 0.13).color, th.bg], startPoint: .top, endPoint: .bottom)
            PatternView(color: th.gold.opacity(0.08), cell: style == 2 ? 40 : 58)
        }
    }

    var progressBar: some View {
        GeometryReader { g in
            ZStack(alignment: .trailing) {
                Rectangle().fill(th.text.opacity(0.12))
                if !s.stayUntilClosed {
                    Rectangle().fill(st.hovering ? th.gold : th.acc).frame(width: g.size.width * CGFloat(progress))
                }
            }
        }
        .frame(height: style == 2 ? 3 : 4)
    }

    var cardBody: some View {
        let pad: CGFloat = style == 0 ? 22 : 18
        let inner = cardWidth - pad * 2 - (style == 1 ? 40 : 0)
        let tw = balancedWidth(text, font: nsFont, maxW: inner)
        return VStack(spacing: 10) {
            if style == 0 {
                HStack(spacing: 8) {
                    CrescentIcon(size: 26)
                    Text(d.title).font(.system(size: 14, weight: .semibold)).foregroundColor(d.special ? th.gold : th.acc)
                    Spacer()
                    closeButton
                }
                HStack(spacing: 8) {
                    Rectangle().fill(th.gold.opacity(0.35)).frame(height: 1)
                    Rectangle().fill(th.gold).frame(width: 8, height: 8).rotationEffect(.degrees(45))
                    Rectangle().fill(th.gold.opacity(0.35)).frame(height: 1)
                }
                .padding(.bottom, 4)
            }
            Text(text)
                .font(Font.custom(nsFont.fontName, size: nsFont.pointSize))
                .foregroundColor(th.text)
                .multilineTextAlignment(.center)
                .lineSpacing(4)
                .frame(width: tw)
                .fixedSize(horizontal: false, vertical: true)
            if !source.isEmpty {
                Text(source).font(.system(size: 12.5)).foregroundColor(th.gold)
            }
            if !virtue.isEmpty {
                Text(virtue).font(.system(size: 12)).foregroundColor(th.muted)
                    .multilineTextAlignment(.center)
                    .frame(width: balancedWidth(virtue, font: NSFont.systemFont(ofSize: 12), maxW: cardWidth - pad * 2))
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(.horizontal, pad)
        .padding(.top, style == 0 ? 18 : pad + 6)
        .padding(.bottom, pad + 4)
        .frame(width: cardWidth)
        .frame(minHeight: style == 0 ? 150 : 90)
        .overlay(alignment: .topTrailing) {
            if style == 1 { closeButton.padding(10) }
        }
        .overlay(alignment: .top) {
            if style == 0 {
                LinearGradient(colors: [th.gold, th.acc], startPoint: .leading, endPoint: .trailing).frame(height: 3)
            }
        }
        .overlay(alignment: .bottom) { progressBar }
        .background(bgView)
        .clipShape(RoundedRectangle(cornerRadius: 16, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).stroke(th.acc.opacity(0.45), lineWidth: 1.2))
    }

    var slim: some View {
        let tw = balancedWidth(text, font: nsFont, maxW: 760)
        return HStack(spacing: 12) {
            CrescentIcon(size: 22)
            Text(text)
                .font(Font.custom(nsFont.fontName, size: nsFont.pointSize))
                .foregroundColor(th.text)
                .multilineTextAlignment(.center)
                .frame(width: tw)
                .fixedSize(horizontal: false, vertical: true)
            closeButton
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 10)
        .frame(minWidth: 340)
        .overlay(alignment: .bottom) { progressBar }
        .background(bgView)
        .clipShape(RoundedRectangle(cornerRadius: 20, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 20, style: .continuous).stroke(th.acc.opacity(0.45), lineWidth: 1.2))
    }
}

final class PopupController {
    private var panel: NSPanel?
    private var state: PopupState?
    private var timer: Timer?
    private var finalFrame = NSRect.zero
    private var slideDy: CGFloat = 0
    private var closing = false

    func show(_ d: PopupData, model: AppModel) {
        closeNow()
        let s = model.s
        let st = PopupState()
        st.total = Double(s.durationSec)
        let root = PopupView(d: d, s: s, th: model.popupTh, st: st, onClose: { [weak self] in self?.beginClose() })
            .environment(\.layoutDirection, .rightToLeft)
        let hv = NSHostingView(rootView: root)
        let size = hv.fittingSize
        let p = NSPanel(contentRect: NSRect(origin: .zero, size: size), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        p.isFloatingPanel = true
        p.level = .statusBar
        p.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
        p.isOpaque = false
        p.backgroundColor = .clear
        p.hasShadow = true
        p.hidesOnDeactivate = false
        p.acceptsMouseMovedEvents = true
        p.isReleasedWhenClosed = false
        p.contentView = hv

        let mouse = NSEvent.mouseLocation
        let screen = NSScreen.screens.first(where: { NSMouseInRect(mouse, $0.frame, false) }) ?? NSScreen.main ?? NSScreen.screens.first
        let vf = screen?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
        let m: CGFloat = 16
        let w = size.width, h = size.height
        var x = vf.maxX - w - m, y = vf.minY + m
        switch s.position {
        case 1: x = vf.minX + m; y = vf.minY + m
        case 2: x = vf.maxX - w - m; y = vf.maxY - h - m
        case 3: x = vf.minX + m; y = vf.maxY - h - m
        case 4: x = vf.midX - w / 2; y = vf.maxY - h - m
        case 5: x = vf.midX - w / 2; y = vf.midY - h / 2
        default: break
        }
        finalFrame = NSRect(x: x, y: y, width: w, height: h)
        // اتجاه الزحلقة حسب مكان الإشعار (إحداثيات الماك بتبدأ من تحت)
        if s.position == 0 || s.position == 1 { slideDy = -34 } else if s.position == 5 { slideDy = -22 } else { slideDy = 34 }

        p.setFrame(finalFrame.offsetBy(dx: 0, dy: slideDy), display: false)
        p.alphaValue = 0
        p.orderFrontRegardless()
        let target = finalFrame
        NSAnimationContext.runAnimationGroup { ctx in
            ctx.duration = 0.34
            ctx.timingFunction = CAMediaTimingFunction(controlPoints: 0.22, 1.0, 0.36, 1.0)
            p.animator().setFrame(target, display: true)
            p.animator().alphaValue = 0.98
        }
        panel = p
        state = st
        closing = false

        if !s.stayUntilClosed {
            let t = Timer(timeInterval: 0.05, repeats: true) { [weak self] _ in self?.step() }
            RunLoop.main.add(t, forMode: .common)
            timer = t
        }
        Sounds.play(s.sound, s.volume)
    }

    private func step() {
        guard let st = state, !closing else { return }
        if !st.hovering { st.elapsed += 0.05 }
        if st.elapsed >= st.total { beginClose() }
    }

    func beginClose() {
        guard let p = panel, !closing else { return }
        closing = true
        timer?.invalidate()
        timer = nil
        let target = finalFrame.offsetBy(dx: 0, dy: slideDy * 0.6)
        NSAnimationContext.runAnimationGroup({ ctx in
            ctx.duration = 0.23
            ctx.timingFunction = CAMediaTimingFunction(name: .easeIn)
            p.animator().setFrame(target, display: true)
            p.animator().alphaValue = 0
        }, completionHandler: { [weak self] in
            p.orderOut(nil)
            if let self = self, self.panel === p {
                self.panel = nil
                self.state = nil
                self.closing = false
            }
        })
    }

    func closeNow() {
        timer?.invalidate()
        timer = nil
        panel?.orderOut(nil)
        panel = nil
        state = nil
        closing = false
    }
}

// MARK: - عناصر الواجهة

struct CardBG: ViewModifier {
    let th: Th
    var tint: Double = 0
    func body(content: Content) -> some View {
        content
            .background(
                RoundedRectangle(cornerRadius: 16, style: .continuous)
                    .fill(LinearGradient(colors: [th.mixCard(tint), th.card], startPoint: .topTrailing, endPoint: .bottomLeading))
            )
            .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).stroke(tint > 0 ? th.acc.opacity(0.35) : th.border, lineWidth: 1))
    }
}

extension View {
    func card(_ th: Th, tint: Double = 0) -> some View { modifier(CardBG(th: th, tint: tint)) }
}

struct Chip: View {
    let text: String
    let color: Color
    var body: some View {
        Text(text)
            .font(.system(size: 11.5, weight: .semibold))
            .foregroundColor(color)
            .padding(.horizontal, 10)
            .padding(.vertical, 4)
            .background(Capsule().fill(color.opacity(0.16)))
            .overlay(Capsule().stroke(color.opacity(0.55), lineWidth: 1))
    }
}

struct PageHeader: View {
    @EnvironmentObject var m: AppModel
    let title: String
    let sub: String
    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(title).font(.system(size: 28, weight: .bold)).foregroundColor(m.th.text)
            if !sub.isEmpty { Text(sub).font(.system(size: 13.5)).foregroundColor(m.th.muted) }
        }
        .padding(.bottom, 6)
    }
}

struct SectionTitle: View {
    @EnvironmentObject var m: AppModel
    let title: String
    var body: some View {
        Text(title).font(.system(size: 15, weight: .semibold)).foregroundColor(m.th.gold).padding(.top, 12)
    }
}

struct RowCard<Content: View>: View {
    @EnvironmentObject var m: AppModel
    let title: String
    var hint: String? = nil
    @ViewBuilder let content: Content
    var body: some View {
        HStack(spacing: 16) {
            VStack(alignment: .leading, spacing: 3) {
                Text(title).font(.system(size: 14, weight: .semibold)).foregroundColor(m.th.text)
                if let h = hint { Text(h).font(.system(size: 12)).foregroundColor(m.th.muted).lineLimit(2) }
            }
            Spacer(minLength: 12)
            content
        }
        .padding(.horizontal, 18)
        .padding(.vertical, 12)
        .background(RoundedRectangle(cornerRadius: 12, style: .continuous).fill(m.th.card))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).stroke(m.th.border, lineWidth: 1))
    }
}

struct AccentButton: View {
    @EnvironmentObject var m: AppModel
    let title: String
    var primary = true
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 13.5, weight: .semibold))
                .foregroundColor(primary ? m.th.ink : m.th.text)
                .padding(.horizontal, 18)
                .padding(.vertical, 9)
                .background(RoundedRectangle(cornerRadius: 9, style: .continuous).fill(primary ? m.th.acc : m.th.input))
                .overlay(RoundedRectangle(cornerRadius: 9, style: .continuous).stroke(primary ? Color.clear : m.th.border, lineWidth: 1))
        }
        .buttonStyle(.plain)
    }
}

struct TimePickerView: View {
    @Binding var value: Int
    var body: some View {
        Picker("", selection: $value) {
            ForEach(Array(stride(from: 0, to: 1440, by: 15)), id: \.self) { m in Text(Util.time(m)).tag(m) }
        }
        .labelsHidden()
        .pickerStyle(.menu)
        .frame(width: 140)
    }
}

struct SwitchView: View {
    @EnvironmentObject var m: AppModel
    @Binding var isOn: Bool
    var body: some View {
        Toggle("", isOn: $isOn).labelsHidden().toggleStyle(.switch).tint(m.th.acc)
    }
}

// MARK: - الصفحات

enum Page: Int, CaseIterable {
    case home, schedule, library, popup, appearance, settings, about
    var title: String {
        ["الرئيسية", "المواعيد", "مكتبة الأذكار", "شكل التذكير", "المظهر", "الإعدادات", "عن البرنامج"][rawValue]
    }
    var icon: String {
        ["house", "clock", "books.vertical", "bell", "paintpalette", "gearshape", "info.circle"][rawValue]
    }
}

struct MainView: View {
    @EnvironmentObject var m: AppModel
    @State private var page: Page = .home

    var body: some View {
        HStack(spacing: 0) {
            sidebar
            ScrollView {
                VStack(alignment: .leading, spacing: 12) {
                    switch page {
                    case .home: HomePage()
                    case .schedule: SchedulePage()
                    case .library: LibraryPage()
                    case .popup: PopupPage()
                    case .appearance: AppearancePage()
                    case .settings: SettingsPage()
                    case .about: AboutPage()
                    }
                }
                .padding(.horizontal, 28)
                .padding(.vertical, 24)
                .frame(maxWidth: 1180)
                .frame(maxWidth: .infinity)
            }
            .background(m.th.bg)
        }
        .frame(minWidth: 1000, minHeight: 620)
        .environment(\.layoutDirection, .rightToLeft)
    }

    var sidebar: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(spacing: 12) {
                CrescentIcon(size: 44)
                VStack(alignment: .leading, spacing: 3) {
                    Text("نور الأذكار").font(.system(size: 17, weight: .bold)).foregroundColor(m.th.text)
                    Text("أَلَا بِذِكْرِ اللَّهِ تَطْمَئِنُّ الْقُلُوبُ").font(.system(size: 11)).foregroundColor(m.th.muted)
                }
            }
            .padding(.horizontal, 18)
            .padding(.top, 26)
            .padding(.bottom, 18)
            Rectangle().fill(m.th.border).frame(height: 1).padding(.horizontal, 18).padding(.bottom, 10)
            ForEach(Page.allCases, id: \.rawValue) { p in
                Button(action: { page = p }) {
                    HStack(spacing: 12) {
                        Image(systemName: p.icon).font(.system(size: 15)).frame(width: 22)
                            .foregroundColor(page == p ? m.th.acc : m.th.muted)
                        Text(p.title).font(.system(size: 14, weight: page == p ? .semibold : .regular))
                            .foregroundColor(page == p ? m.th.text : m.th.muted)
                        Spacer()
                    }
                    .padding(.horizontal, 14)
                    .padding(.vertical, 11)
                    .background(RoundedRectangle(cornerRadius: 10, style: .continuous).fill(page == p ? m.th.cardHi : Color.clear))
                    .overlay(alignment: .leading) {
                        if page == p { RoundedRectangle(cornerRadius: 2).fill(m.th.acc).frame(width: 4, height: 22).offset(x: -6) }
                    }
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .padding(.horizontal, 10)
            }
            Spacer()
            Text("بدون إنترنت • بدون تتبع • الإصدار 1.0").font(.system(size: 11)).foregroundColor(m.th.muted)
                .frame(maxWidth: .infinity).padding(.bottom, 16)
        }
        .frame(width: 236)
        .background(m.th.side)
    }
}

// ---------- الرئيسية ----------
struct HomePage: View {
    @EnvironmentObject var m: AppModel

    var body: some View {
        TimelineView(.periodic(from: Date(), by: 15)) { _ in
            content
        }
    }

    var content: some View {
        VStack(alignment: .leading, spacing: 14) {
            VStack(alignment: .leading, spacing: 6) {
                Text("السلام عليكم").font(.system(size: 28, weight: .bold)).foregroundColor(m.th.text)
                Text(Util.dateLine()).font(.system(size: 13.5, weight: .semibold)).foregroundColor(m.th.gold)
                Text(Calendar.current.component(.hour, from: Date()) < 12 ? "صباح الخير — ليكن ذكر الله رفيق يومك" : "مساء الخير — ليكن ذكر الله رفيق يومك")
                    .font(.system(size: 13.5)).foregroundColor(m.th.muted)
            }
            HStack(spacing: 10) {
                AccentButton(title: "عرض ذكر الآن") { m.showDhikr(scheduled: false) }
                if m.isPaused {
                    AccentButton(title: "استئناف التذكير") { m.resume() }
                }
                Menu {
                    Button("نصف ساعة") { m.pauseFor(30) }
                    Button("ساعة") { m.pauseFor(60) }
                    Button("ساعتين") { m.pauseFor(120) }
                    Button("حتى الغد") { m.pauseUntilTomorrow() }
                } label: {
                    Text("إيقاف مؤقت").font(.system(size: 13.5, weight: .semibold))
                }
                .menuStyle(.borderlessButton)
                .fixedSize()
                .padding(.horizontal, 14).padding(.vertical, 8)
                .background(RoundedRectangle(cornerRadius: 9).fill(m.th.input))
                .overlay(RoundedRectangle(cornerRadius: 9).stroke(m.th.border, lineWidth: 1))
                Spacer()
            }
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 210), spacing: 14)], spacing: 14) {
                nextCard
                todayCard
                streakCard
                weekCard
            }
            TimelineCard()
            ChartCard()
        }
    }

    var nextCard: some View {
        let (big, sub) = m.describe()
        return VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("التذكير القادم").font(.system(size: 13)).foregroundColor(m.th.muted)
                Spacer()
                Chip(text: m.isPaused ? "متوقف" : m.nextChip(), color: m.isPaused ? m.th.gold : m.th.acc)
            }
            Text(big).font(.system(size: m.isPaused ? 20 : 30, weight: .bold)).foregroundColor(m.th.text)
            Text(m.isPaused ? sub : m.nextLabel()).font(.system(size: 12)).foregroundColor(m.isPaused ? m.th.gold : m.th.muted).lineLimit(1)
        }
        .padding(18)
        .frame(maxWidth: .infinity, minHeight: 140, alignment: .topLeading)
        .card(m.th, tint: 0.18)
    }

    var todayCard: some View {
        let done = m.todayCount, plan = m.slotsToday().count
        let frac = plan > 0 ? min(1.0, Double(done) / Double(plan)) : 0
        return VStack(alignment: .leading, spacing: 10) {
            Text("تذكيرات اليوم").font(.system(size: 13)).foregroundColor(m.th.muted)
            HStack {
                Text(plan > 0 ? "\(done) / \(plan)" : "\(done)")
                    .font(.system(size: 28, weight: .bold)).foregroundColor(m.th.text)
                    .environment(\.layoutDirection, .leftToRight)
                Spacer()
                ZStack {
                    Circle().stroke(m.th.input, lineWidth: 6)
                    Circle().trim(from: 0, to: CGFloat(frac)).stroke(m.th.acc, style: StrokeStyle(lineWidth: 6, lineCap: .round)).rotationEffect(.degrees(-90))
                    Text("\(Int((frac * 100).rounded()))%").font(.system(size: 11, weight: .semibold)).foregroundColor(frac > 0 ? m.th.text : m.th.muted)
                }
                .frame(width: 52, height: 52)
            }
            Text(plan > 0 ? "الهدف اليومي: \(plan) تذكير" : "لا توجد مواعيد اليوم").font(.system(size: 12)).foregroundColor(m.th.muted)
        }
        .padding(18)
        .frame(maxWidth: .infinity, minHeight: 140, alignment: .topLeading)
        .card(m.th)
    }

    var streakCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("أيام متتالية").font(.system(size: 13)).foregroundColor(m.th.muted)
                Spacer()
                if m.todayCount > 0 { Chip(text: "نشِط اليوم", color: m.th.gold) }
            }
            HStack {
                Text("\(m.streakDays)").font(.system(size: 30, weight: .bold)).foregroundColor(m.th.text)
                Spacer()
                ZStack {
                    Circle().fill(m.th.gold.opacity(0.15)).frame(width: 50, height: 50)
                    starPath(cx: 17, cy: 17, r: 17, points: 8, inner: 0.62).fill(m.th.gold).frame(width: 34, height: 34)
                }
            }
            Text("الثبات على الذكر").font(.system(size: 12)).foregroundColor(m.th.muted)
        }
        .padding(18)
        .frame(maxWidth: .infinity, minHeight: 140, alignment: .topLeading)
        .card(m.th)
    }

    var weekCard: some View {
        let wk = m.last7()
        let mx = max(1, wk.max() ?? 1)
        return VStack(alignment: .leading, spacing: 10) {
            Text("هذا الأسبوع").font(.system(size: 13)).foregroundColor(m.th.muted)
            HStack(alignment: .bottom) {
                Text("\(wk.reduce(0, +))").font(.system(size: 30, weight: .bold)).foregroundColor(m.th.text)
                Spacer()
                HStack(alignment: .bottom, spacing: 4) {
                    ForEach(0..<7, id: \.self) { i in
                        RoundedRectangle(cornerRadius: 2)
                            .fill(i == 6 ? m.th.acc : m.th.mixCard(0.42))
                            .frame(width: 7, height: wk[i] == 0 ? 3 : max(5, 38 * CGFloat(wk[i]) / CGFloat(mx)))
                    }
                }
                .frame(height: 40, alignment: .bottom)
            }
            Text("الإجمالي الكلي: \(m.s.totalCount)").font(.system(size: 12)).foregroundColor(m.th.muted)
        }
        .padding(18)
        .frame(maxWidth: .infinity, minHeight: 140, alignment: .topLeading)
        .card(m.th)
    }
}

struct TimelineCard: View {
    @EnvironmentObject var m: AppModel
    var body: some View {
        let slots = m.slotsToday()
        let shown = m.shownSlots()
        let shownCount = slots.filter { shown.contains($0) }.count
        let s = m.s
        let active = s.days[Util.weekdayIndex(Date())]
        let start = s.startMin
        let end = s.endMin > s.startMin ? s.endMin : 1439
        let nm = Util.minuteOf(Date())
        let next = slots.first(where: { $0 > nm })
        let th = m.th
        return VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("رحلة الذكر اليوم").font(.system(size: 16, weight: .semibold)).foregroundColor(th.text)
                Spacer()
                Chip(text: "ظهر \(shownCount) من \(slots.count)", color: th.acc)
            }
            if !active {
                Text("اليوم غير مفعّل في المواعيد").font(.system(size: 13)).foregroundColor(th.muted).frame(maxWidth: .infinity).padding(.vertical, 20)
            } else {
                Canvas { ctx, size in
                    let left: CGFloat = 14, right = size.width - 14, ty: CGFloat = 34
                    // الوقت بيمشي من اليمين للشمال
                    func X(_ mm: Int) -> CGFloat {
                        if end <= start { return right }
                        let f = min(1, max(0, CGFloat(mm - start) / CGFloat(end - start)))
                        return right - f * (right - left)
                    }
                    ctx.fill(Path(roundedRect: CGRect(x: left, y: ty - 3, width: right - left, height: 6), cornerRadius: 3), with: .color(th.input))
                    func quiet(_ on: Bool, _ from: Int, _ to: Int) {
                        if !on || from == to { return }
                        let segs: [(Int, Int)] = from < to ? [(from, to)] : [(from, 1440), (0, to)]
                        for (a, z) in segs {
                            let s0 = max(a, start), s1 = min(z, end)
                            if s1 <= s0 { continue }
                            let x0 = X(s0), x1 = X(s1)
                            ctx.fill(Path(CGRect(x: x1, y: ty - 6, width: x0 - x1, height: 12)), with: .color(th.gold.opacity(th.light ? 0.35 : 0.28)))
                        }
                    }
                    quiet(s.quiet1On, s.quiet1From, s.quiet1To)
                    quiet(s.quiet2On, s.quiet2From, s.quiet2To)
                    let xn = X(nm)
                    if xn < right - 1 {
                        ctx.fill(Path(roundedRect: CGRect(x: xn, y: ty - 3, width: right - xn, height: 6), cornerRadius: 3), with: .color(th.d.input.blend(th.accent, 0.4).color))
                    }
                    if slots.count <= 64 {
                        for mm in slots {
                            let x = X(mm)
                            let was = shown.contains(mm), passed = mm <= nm
                            let r = CGRect(x: x - 4, y: ty - 4, width: 8, height: 8)
                            ctx.fill(Path(ellipseIn: r), with: .color(was ? th.acc : th.card))
                            ctx.stroke(Path(ellipseIn: r), with: .color(was ? th.acc : (passed ? th.muted : th.border)), lineWidth: 1.5)
                        }
                    }
                    if let nx = next {
                        let x = X(nx)
                        ctx.fill(Path(ellipseIn: CGRect(x: x - 13, y: ty - 13, width: 26, height: 26)), with: .color(th.acc.opacity(0.25)))
                        ctx.fill(Path(ellipseIn: CGRect(x: x - 8, y: ty - 8, width: 16, height: 16)), with: .color(th.card))
                        ctx.stroke(Path(ellipseIn: CGRect(x: x - 8, y: ty - 8, width: 16, height: 16)), with: .color(th.acc), lineWidth: 2.5)
                        ctx.draw(Text("القادم " + Util.time(nx)).font(.system(size: 11)).foregroundColor(th.acc), at: CGPoint(x: min(max(x, 50), size.width - 50), y: 8))
                    }
                    func marker(_ mm: Int, _ label: String) {
                        if mm < start || mm > end { return }
                        let x = X(mm), y = ty + 16
                        var dm = Path()
                        dm.move(to: CGPoint(x: x, y: y - 6)); dm.addLine(to: CGPoint(x: x + 6, y: y))
                        dm.addLine(to: CGPoint(x: x, y: y + 6)); dm.addLine(to: CGPoint(x: x - 6, y: y)); dm.closeSubpath()
                        ctx.fill(dm, with: .color(th.gold))
                        ctx.draw(Text(label).font(.system(size: 11)).foregroundColor(th.gold), at: CGPoint(x: x, y: y + 16))
                    }
                    if s.morningOn { marker(s.morningMin, "الصباح") }
                    if s.eveningOn { marker(s.eveningMin, "المساء") }
                    ctx.draw(Text(Util.time(start)).font(.system(size: 11)).foregroundColor(th.muted), at: CGPoint(x: right - 24, y: ty + 18))
                    ctx.draw(Text(Util.time(end)).font(.system(size: 11)).foregroundColor(th.muted), at: CGPoint(x: left + 26, y: ty + 18))
                }
                .frame(height: 76)
                .environment(\.layoutDirection, .leftToRight)
                Text("النقطة الملوّنة = تذكير ظهر" + ((s.quiet1On || s.quiet2On) ? "   •   الذهبي = ساعات الهدوء" : ""))
                    .font(.system(size: 11.5)).foregroundColor(th.muted).frame(maxWidth: .infinity)
            }
        }
        .padding(18)
        .card(th)
    }
}

struct ChartCard: View {
    @EnvironmentObject var m: AppModel
    var body: some View {
        let vals = m.last7()
        let sum = vals.reduce(0, +)
        let mx = max(1, vals.max() ?? 1)
        let th = m.th
        let avg = Double(sum) / 7.0
        return VStack(alignment: .leading, spacing: 12) {
            HStack {
                Text("آخر 7 أيام").font(.system(size: 16, weight: .semibold)).foregroundColor(th.text)
                Spacer()
                Chip(text: String(format: "المتوسط اليومي: %.1f", avg), color: th.gold)
            }
            if sum == 0 {
                VStack(spacing: 10) {
                    starPath(cx: 20, cy: 20, r: 20, points: 8, inner: 0.62).fill(th.gold.opacity(0.35)).frame(width: 40, height: 40)
                    Text("ستظهر إحصائياتك هنا بعد أول تذكير").font(.system(size: 13)).foregroundColor(th.muted)
                }
                .frame(maxWidth: .infinity, minHeight: 170)
            } else {
                HStack(alignment: .bottom, spacing: 0) {
                    ForEach(0..<7, id: \.self) { i in
                        let today = i == 6
                        let day = Date().addingTimeInterval(Double(i - 6) * 86400)
                        VStack(spacing: 6) {
                            Text("\(vals[i])").font(.system(size: 12, weight: .semibold)).foregroundColor(today ? th.acc : th.text)
                            RoundedRectangle(cornerRadius: 6)
                                .fill(today ? th.acc : th.mixCard(0.45))
                                .frame(width: 34, height: vals[i] == 0 ? 3 : max(6, 130 * CGFloat(vals[i]) / CGFloat(mx)))
                            Text(today ? "اليوم" : Util.shortDays[Util.weekdayIndex(day)])
                                .font(.system(size: 11.5, weight: today ? .semibold : .regular)).foregroundColor(today ? th.text : th.muted)
                        }
                        .frame(maxWidth: .infinity)
                    }
                }
                .frame(height: 190, alignment: .bottom)
                .environment(\.layoutDirection, .leftToRight)
            }
        }
        .padding(18)
        .card(th)
    }
}

// ---------- المواعيد ----------
struct SchedulePage: View {
    @EnvironmentObject var m: AppModel
    let order = [6, 0, 1, 2, 3, 4, 5]

    func intervalLabel(_ v: Int) -> String {
        if v < 60 { return "كل \(v)" + (v <= 10 ? " دقائق" : " دقيقة") }
        if v == 60 { return "كل ساعة" }
        if v == 90 { return "كل ساعة ونصف" }
        if v == 120 { return "كل ساعتين" }
        return "كل \(v / 60) ساعات"
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "المواعيد", sub: "متى وكل كم يظهر التذكير")
            SectionTitle(title: "التذكير المتكرر")
            RowCard(title: "كل كم يظهر التذكير؟", hint: "المدة بين كل تذكير والذي بعده") {
                Picker("", selection: $m.s.intervalMin) {
                    ForEach(AppSettings.intervals, id: \.self) { v in Text(intervalLabel(v)).tag(v) }
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 180)
            }
            RowCard(title: "يبدأ الساعة") { TimePickerView(value: $m.s.startMin) }
            RowCard(title: "ينتهي الساعة", hint: "لو وقت الانتهاء قبل البداية، يستمر حتى منتصف الليل") { TimePickerView(value: $m.s.endMin) }
            VStack(alignment: .leading, spacing: 10) {
                Text("الأيام").font(.system(size: 14, weight: .semibold)).foregroundColor(m.th.text)
                Text("الضغط على اليوم يشغّله أو يوقفه").font(.system(size: 12)).foregroundColor(m.th.muted)
                HStack(spacing: 8) {
                    ForEach(order, id: \.self) { i in
                        let on = m.s.days[i]
                        Button(action: { m.s.days[i].toggle() }) {
                            HStack(spacing: 5) {
                                Text(Util.dayNames[i]).font(.system(size: 13, weight: on ? .semibold : .regular))
                                if on { Image(systemName: "checkmark").font(.system(size: 10, weight: .bold)).foregroundColor(m.th.acc) }
                            }
                            .foregroundColor(on ? m.th.text : m.th.muted)
                            .padding(.horizontal, 14).padding(.vertical, 8)
                            .background(Capsule().fill(on ? m.th.mixCard(0.26) : m.th.input))
                            .overlay(Capsule().stroke(on ? m.th.acc : m.th.border, lineWidth: on ? 1.5 : 1))
                        }
                        .buttonStyle(.plain)
                    }
                }
            }
            .padding(18)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(RoundedRectangle(cornerRadius: 12).fill(m.th.card))
            .overlay(RoundedRectangle(cornerRadius: 12).stroke(m.th.border, lineWidth: 1))
            RowCard(title: "ترتيب الأذكار") {
                Picker("", selection: $m.s.randomOrder) {
                    Text("عشوائي").tag(true)
                    Text("بالترتيب").tag(false)
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 160)
            }

            SectionTitle(title: "ساعات الهدوء (لا يظهر فيها أي تذكير)")
            RowCard(title: "فترة هدوء أولى", hint: "مثلًا وقت العمل أو الدراسة") { SwitchView(isOn: $m.s.quiet1On) }
            RowCard(title: "من — إلى") {
                HStack(spacing: 8) {
                    TimePickerView(value: $m.s.quiet1From)
                    Text("إلى").foregroundColor(m.th.muted)
                    TimePickerView(value: $m.s.quiet1To)
                }
            }
            RowCard(title: "فترة هدوء ثانية", hint: "مثلًا وقت النوم") { SwitchView(isOn: $m.s.quiet2On) }
            RowCard(title: "من — إلى") {
                HStack(spacing: 8) {
                    TimePickerView(value: $m.s.quiet2From)
                    Text("إلى").foregroundColor(m.th.muted)
                    TimePickerView(value: $m.s.quiet2To)
                }
            }

            SectionTitle(title: "أذكار الصباح والمساء")
            RowCard(title: "تذكير بأذكار الصباح") { SwitchView(isOn: $m.s.morningOn) }
            RowCard(title: "وقت أذكار الصباح") { TimePickerView(value: $m.s.morningMin) }
            RowCard(title: "تذكير بأذكار المساء") { SwitchView(isOn: $m.s.eveningOn) }
            RowCard(title: "وقت أذكار المساء") { TimePickerView(value: $m.s.eveningMin) }

            SectionTitle(title: "الشاشة المقفولة")
            RowCard(title: "تأجيل التذكير والشاشة مقفولة", hint: "يظهر بعد فتح الشاشة بدل ما يضيع") { SwitchView(isOn: $m.s.deferWhenLocked) }
        }
    }
}

// ---------- المكتبة ----------
struct LibraryPage: View {
    @EnvironmentObject var m: AppModel
    @State private var newText = ""
    @State private var newSource = ""

    var body: some View {
        let list = m.allDhikr
        let on = list.filter { $0.enabled }.count
        return VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "مكتبة الأذكار", sub: "مفعّل \(on) من \(list.count) — الضغط على الدائرة يفعّل الذكر أو يعطّله")
            ForEach(list) { d in
                HStack(spacing: 14) {
                    Button(action: { m.toggle(d) }) {
                        ZStack {
                            Circle().fill(d.enabled ? m.th.acc : Color.clear)
                            Circle().stroke(d.enabled ? m.th.acc : m.th.muted, lineWidth: 1.5)
                            if d.enabled { Image(systemName: "checkmark").font(.system(size: 10, weight: .bold)).foregroundColor(m.th.ink) }
                        }
                        .frame(width: 22, height: 22)
                    }
                    .buttonStyle(.plain)
                    VStack(alignment: .leading, spacing: 3) {
                        Text(d.text).font(.system(size: 14, weight: .semibold)).foregroundColor(d.enabled ? m.th.text : m.th.muted).lineLimit(1)
                        Text(d.custom ? ((d.source.isEmpty ? "" : d.source + " • ") + "مُضاف") : d.source)
                            .font(.system(size: 11.5)).foregroundColor(d.custom ? m.th.gold : m.th.muted)
                    }
                    Spacer()
                    if d.custom {
                        Button(action: { m.customs.removeAll { $0.id == d.id } }) {
                            Image(systemName: "trash").foregroundColor(m.th.muted)
                        }
                        .buttonStyle(.plain)
                        .help("حذف هذا الذكر")
                    }
                }
                .padding(.horizontal, 16).padding(.vertical, 10)
                .background(RoundedRectangle(cornerRadius: 10).fill(m.th.card))
                .overlay(RoundedRectangle(cornerRadius: 10).stroke(m.th.border, lineWidth: 1))
            }
            SectionTitle(title: "إضافة ذكر أو دعاء جديد")
            HStack(spacing: 10) {
                TextField("نص الذكر أو الدعاء", text: $newText)
                    .textFieldStyle(.roundedBorder)
                TextField("المصدر (اختياري)", text: $newSource)
                    .textFieldStyle(.roundedBorder)
                    .frame(width: 220)
            }
            HStack(spacing: 10) {
                AccentButton(title: "إضافة") {
                    let t = Util.clean(newText, 400)
                    if t.isEmpty || m.customs.count >= 500 { return }
                    m.customs.append(CustomDhikr(text: t, source: Util.clean(newSource, 120)))
                    newText = ""; newSource = ""
                }
                AccentButton(title: "تفعيل الكل", primary: false) { m.enableAll() }
                Spacer()
            }
        }
    }
}

// ---------- شكل التذكير ----------
struct PopupPage: View {
    @EnvironmentObject var m: AppModel
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "شكل التذكير", sub: "مدة ظهور الإشعار ومكانه وشكله")
            SectionTitle(title: "مدة الظهور")
            RowCard(title: "مدة ظهور التذكير (بالثواني)", hint: "من 3 إلى 600 ثانية — ويتوقف العدّ عند وضع الماوس عليه") {
                HStack(spacing: 0) {
                    Button(action: { step(-1) }) { Image(systemName: "minus").frame(width: 34, height: 30) }.buttonStyle(.plain)
                    Text("\(m.s.durationSec) ثانية").font(.system(size: 13.5, weight: .semibold)).frame(width: 90)
                    Button(action: { step(1) }) { Image(systemName: "plus").frame(width: 34, height: 30) }.buttonStyle(.plain)
                }
                .foregroundColor(m.s.stayUntilClosed ? m.th.muted : m.th.text)
                .background(RoundedRectangle(cornerRadius: 9).fill(m.th.input))
                .overlay(RoundedRectangle(cornerRadius: 9).stroke(m.th.border, lineWidth: 1))
                .disabled(m.s.stayUntilClosed)
            }
            RowCard(title: "يبقى ظاهرًا حتى يُغلق يدويًا", hint: "يُغلق بزر ×") { SwitchView(isOn: $m.s.stayUntilClosed) }

            SectionTitle(title: "المكان")
            RowCard(title: "مكان الظهور") {
                Picker("", selection: $m.s.position) {
                    Text("أسفل اليمين").tag(0); Text("أسفل اليسار").tag(1); Text("أعلى اليمين").tag(2)
                    Text("أعلى اليسار").tag(3); Text("أعلى المنتصف").tag(4); Text("منتصف الشاشة").tag(5)
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 180)
            }

            SectionTitle(title: "الشكل والخط")
            RowCard(title: "شكل الإشعار", hint: "الشريط الرفيع يعرض الذكر فقط في سطر بالعرض، ليأخذ أقل مساحة من الشاشة") {
                Picker("", selection: Binding(get: { m.s.popupStyle }, set: { m.s.popupStyle = $0; m.showDhikr(scheduled: false) })) {
                    Text("بطاقة كاملة").tag(0); Text("بطاقة مختصرة").tag(1); Text("شريط رفيع (الذكر فقط)").tag(2)
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 220)
            }
            RowCard(title: "خط الذكر", hint: "الخط المستخدم لنص الذكر في الإشعار") {
                Picker("", selection: Binding(get: { m.s.dhikrFont }, set: { m.s.dhikrFont = $0; m.showDhikr(scheduled: false) })) {
                    ForEach(0..<DHIKR_FONTS.count, id: \.self) { i in Text(DHIKR_FONT_NAMES[i]).tag(i) }
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 260)
            }
            RowCard(title: "حجم خط الذكر") {
                Picker("", selection: $m.s.fontSize) {
                    Text("صغير").tag(0); Text("متوسط").tag(1); Text("كبير").tag(2); Text("كبير جدًا").tag(3)
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 160)
            }
            RowCard(title: "إظهار التشكيل") { SwitchView(isOn: $m.s.showTashkeel) }
            RowCard(title: "إظهار المصدر", hint: "مثل: متفق عليه، رواه مسلم") { SwitchView(isOn: $m.s.showSource) }
            RowCard(title: "إظهار فضل الذكر") { SwitchView(isOn: $m.s.showVirtue) }

            SectionTitle(title: "الصوت")
            RowCard(title: "صوت التنبيه") {
                Picker("", selection: Binding(get: { m.s.sound }, set: { m.s.sound = $0; Sounds.play($0, m.s.volume) })) {
                    ForEach(0..<Sounds.names.count, id: \.self) { i in Text(Sounds.names[i]).tag(i) }
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 180)
            }
            RowCard(title: "مستوى الصوت", hint: "لنغمات البرنامج فقط") {
                Picker("", selection: Binding(get: { m.s.volume }, set: { m.s.volume = $0; Sounds.play(m.s.sound, $0) })) {
                    ForEach([20, 40, 60, 80, 100], id: \.self) { v in Text("\(v)%").tag(v) }
                }
                .labelsHidden().pickerStyle(.menu).frame(width: 120)
            }
            HStack { Spacer(); AccentButton(title: "تجربة التذكير الآن") { m.showDhikr(scheduled: false) }; Spacer() }
                .padding(.top, 10)
        }
    }

    func step(_ d: Int) {
        let v = m.s.durationSec
        let big = d > 0 ? v >= 60 : v > 60
        m.s.durationSec = clampInt(v + d * (big ? 5 : 1), 3, 600)
    }
}

// ---------- المظهر ----------
struct ThemeSwatch: View {
    let index: Int
    let accentIndex: Int
    let selected: Bool
    var body: some View {
        let t = Th.make(index, accentIndex)
        return VStack(spacing: 0) {
            HStack(spacing: 0) {
                VStack(alignment: .leading, spacing: 8) {
                    HStack(spacing: 8) {
                        Circle().fill(t.acc).frame(width: 14, height: 14)
                        VStack(alignment: .leading, spacing: 4) {
                            RoundedRectangle(cornerRadius: 2).fill(t.text).frame(width: 70, height: 4)
                            RoundedRectangle(cornerRadius: 2).fill(t.muted).frame(width: 46, height: 3)
                        }
                    }
                    .padding(9)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(RoundedRectangle(cornerRadius: 7).fill(t.card))
                    RoundedRectangle(cornerRadius: 7).fill(t.card).frame(height: 22)
                        .overlay(RoundedRectangle(cornerRadius: 2).fill(t.gold).frame(width: 60, height: 4).padding(.leading, 10), alignment: .leading)
                }
                .padding(10)
                VStack(alignment: .leading, spacing: 5) {
                    RoundedRectangle(cornerRadius: 2).fill(t.acc).frame(width: 28, height: 5)
                    RoundedRectangle(cornerRadius: 2).fill(t.muted).frame(width: 20, height: 4)
                    Spacer()
                }
                .padding(8)
                .frame(width: 46)
                .frame(maxHeight: .infinity)
                .background(t.side)
            }
            .frame(height: 86)
            Text(t.d.name).font(.system(size: 13.5, weight: .semibold)).foregroundColor(t.text).padding(.vertical, 8)
        }
        .frame(width: 200)
        .background(t.bg)
        .clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).stroke(selected ? t.acc : t.border, lineWidth: selected ? 2.5 : 1))
        .overlay(alignment: .bottomTrailing) {
            if selected {
                Image(systemName: "checkmark.circle.fill").font(.system(size: 18)).foregroundColor(t.acc).padding(8)
            }
        }
    }
}

struct AccentDot: View {
    let index: Int
    let theme: Int
    let selected: Bool
    var body: some View {
        let c = Th.make(theme, index)
        return VStack(spacing: 6) {
            ZStack {
                Circle().fill(c.acc).frame(width: 40, height: 40)
                if selected {
                    Circle().stroke(c.acc, lineWidth: 2.5).frame(width: 50, height: 50)
                    Image(systemName: "checkmark").font(.system(size: 14, weight: .bold)).foregroundColor(c.ink)
                }
            }
            .frame(width: 52, height: 52)
            Text(ACCENT_NAMES[index]).font(.system(size: 11.5, weight: selected ? .semibold : .regular))
        }
        .frame(width: 70)
    }
}

struct AppearancePage: View {
    @EnvironmentObject var m: AppModel
    let cols = [GridItem(.fixed(200), spacing: 16), GridItem(.fixed(200), spacing: 16), GridItem(.fixed(200), spacing: 16)]

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "المظهر", sub: "اختيار الثيم واللون — يُطبَّق على البرنامج كله فورًا")
            SectionTitle(title: "ثيم البرنامج")
            LazyVGrid(columns: cols, spacing: 16) {
                ForEach(0..<THEMES.count, id: \.self) { i in
                    ThemeSwatch(index: i, accentIndex: m.s.accent, selected: m.s.themeIndex == i)
                        .onTapGesture { m.s.themeIndex = i }
                }
            }
            .frame(maxWidth: .infinity)
            SectionTitle(title: "اللون الأساسي")
            HStack(spacing: 6) {
                ForEach(0..<ACCENTS.count, id: \.self) { i in
                    AccentDot(index: i, theme: m.s.themeIndex, selected: m.s.accent == i)
                        .foregroundColor(m.th.muted)
                        .onTapGesture { m.s.accent = i }
                }
            }
            .frame(maxWidth: .infinity)

            SectionTitle(title: "مظهر الإشعار")
            RowCard(title: "نفس مظهر البرنامج", hint: "عند الإيقاف يمكن اختيار ثيم ولون خاصين بالإشعار فقط") {
                SwitchView(isOn: Binding(get: { m.s.popupThemeMode == 0 }, set: { on in
                    var st = m.s
                    st.popupThemeMode = on ? 0 : 1
                    if !on && st.popupTheme == 0 && st.popupAccent == 0 { st.popupTheme = st.themeIndex; st.popupAccent = st.accent }
                    m.s = st
                    m.showDhikr(scheduled: false)
                }))
            }
            if m.s.popupThemeMode == 1 {
                Text("ثيم الإشعار").font(.system(size: 13.5, weight: .semibold)).foregroundColor(m.th.muted).frame(maxWidth: .infinity)
                LazyVGrid(columns: cols, spacing: 16) {
                    ForEach(0..<THEMES.count, id: \.self) { i in
                        ThemeSwatch(index: i, accentIndex: m.s.popupAccent, selected: m.s.popupTheme == i)
                            .onTapGesture { m.s.popupTheme = i; m.showDhikr(scheduled: false) }
                    }
                }
                .frame(maxWidth: .infinity)
                Text("لون الإشعار").font(.system(size: 13.5, weight: .semibold)).foregroundColor(m.th.muted).frame(maxWidth: .infinity)
                HStack(spacing: 6) {
                    ForEach(0..<ACCENTS.count, id: \.self) { i in
                        AccentDot(index: i, theme: m.s.popupTheme, selected: m.s.popupAccent == i)
                            .foregroundColor(m.th.muted)
                            .onTapGesture { m.s.popupAccent = i; m.showDhikr(scheduled: false) }
                    }
                }
                .frame(maxWidth: .infinity)
            }
            HStack { Spacer(); AccentButton(title: "عرض إشعار تجريبي") { m.showDhikr(scheduled: false) }; Spacer() }
                .padding(.top, 12)
        }
    }
}

// ---------- الإعدادات ----------
struct SettingsPage: View {
    @EnvironmentObject var m: AppModel
    @State private var loginOn = false
    @State private var confirmReset = false
    @State private var confirmStats = false

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "الإعدادات", sub: "إعدادات عامة")
            SectionTitle(title: "التشغيل")
            if #available(macOS 13.0, *) {
                RowCard(title: "يعمل تلقائيًا عند تسجيل الدخول", hint: "يمكن إيقافه أيضًا من إعدادات النظام ← عناصر تسجيل الدخول") {
                    Toggle("", isOn: Binding(get: { loginOn }, set: { v in
                        do {
                            if v { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
                        } catch { }
                        loginOn = SMAppService.mainApp.status == .enabled
                    }))
                    .labelsHidden().toggleStyle(.switch).tint(m.th.acc)
                }
                .onAppear { loginOn = SMAppService.mainApp.status == .enabled }
            } else {
                RowCard(title: "يعمل تلقائيًا عند تسجيل الدخول", hint: "على macOS 12: إعدادات النظام ← المستخدمون ← عناصر تسجيل الدخول") { EmptyView() }
            }
            SectionTitle(title: "البيانات")
            RowCard(title: "مكان حفظ الإعدادات", hint: Store.dir.path) {
                AccentButton(title: "فتح المجلد", primary: false) { NSWorkspace.shared.open(Store.dir) }
            }
            RowCard(title: "مسح الإحصائيات") {
                AccentButton(title: "مسح الإحصائيات", primary: false) { confirmStats = true }
            }
            RowCard(title: "إعادة ضبط الإعدادات") {
                AccentButton(title: "استرجاع الافتراضي", primary: false) { confirmReset = true }
            }
            SectionTitle(title: "إغلاق")
            RowCard(title: "إيقاف البرنامج تمامًا", hint: "إغلاق النافذة فقط يُبقيه يعمل في شريط القوائم أعلى الشاشة") {
                AccentButton(title: "إغلاق البرنامج نهائيًا", primary: false) { NSApp.terminate(nil) }
            }
        }
        .alert("مسح عدد التذكيرات والأيام المتتالية؟", isPresented: $confirmStats) {
            Button("مسح", role: .destructive) { m.resetStats() }
            Button("إلغاء", role: .cancel) { }
        }
        .alert("إرجاع كل الإعدادات للوضع الافتراضي؟", isPresented: $confirmReset) {
            Button("استرجاع", role: .destructive) { m.resetSettings() }
            Button("إلغاء", role: .cancel) { }
        } message: {
            Text("الأذكار المضافة ستبقى كما هي")
        }
    }
}

// ---------- عن البرنامج ----------
struct AboutPage: View {
    @EnvironmentObject var m: AppModel
    let privacy = [
        "يعمل بالكامل بدون إنترنت، ولا يحتوي على أي كود اتصال بالشبكة.",
        "لا يجمع أي بيانات ولا يرسل شيئًا لأي جهة.",
        "الإعدادات محفوظة في ملف صغير داخل مجلد Application Support على جهازك.",
        "لا يحتوي على إعلانات أو روابط أو طلبات دفع.",
    ]
    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            PageHeader(title: "نور الأذكار", sub: "الإصدار 1.0 — نسخة الماك")
            SectionTitle(title: "الخصوصية والأمان")
            ForEach(privacy, id: \.self) { p in RowCard(title: p) { EmptyView() } }
            SectionTitle(title: "خفيف على الجهاز")
            RowCard(title: "يتحقق من الساعة مرة كل 15 ثانية فقط", hint: "ويعمل في الخلفية من شريط القوائم أعلى الشاشة") { EmptyView() }
            SectionTitle(title: "إزالة البرنامج")
            RowCard(title: "الإغلاق من أيقونة شريط القوائم ← خروج، ثم سحب البرنامج إلى سلة المهملات", hint: "ويمكن حذف مجلد الإعدادات من صفحة «الإعدادات»") { EmptyView() }
        }
    }
}

// MARK: - التطبيق

final class AppDelegate: NSObject, NSApplicationDelegate, NSWindowDelegate {
    let model = AppModel()
    let popups = PopupController()
    var statusItem: NSStatusItem?
    var window: NSWindow?
    var resumeItem: NSMenuItem?

    func applicationDidFinishLaunching(_ notification: Notification) {
        model.showPopup = { [weak self] d in
            guard let self = self else { return }
            self.popups.show(d, model: self.model)
        }
        model.onThemeChange = { [weak self] in self?.applyAppearance() }
        model.start()
        buildStatusItem()
        showMain()
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showMain()
        return true
    }

    func buildStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let img = NSImage(systemSymbolName: "moon.stars.fill", accessibilityDescription: "نور الأذكار") {
            img.isTemplate = true
            item.button?.image = img
        }
        let menu = NSMenu()
        menu.addItem(withTitle: "فتح البرنامج", action: #selector(openMain), keyEquivalent: "")
        menu.addItem(withTitle: "عرض ذكر الآن", action: #selector(showNow), keyEquivalent: "")
        let pauseItem = NSMenuItem(title: "إيقاف مؤقت", action: nil, keyEquivalent: "")
        let sub = NSMenu()
        sub.addItem(withTitle: "نصف ساعة", action: #selector(pause30), keyEquivalent: "")
        sub.addItem(withTitle: "ساعة", action: #selector(pause60), keyEquivalent: "")
        sub.addItem(withTitle: "ساعتين", action: #selector(pause120), keyEquivalent: "")
        sub.addItem(withTitle: "حتى الغد", action: #selector(pauseTomorrow), keyEquivalent: "")
        for i in sub.items { i.target = self }
        pauseItem.submenu = sub
        menu.addItem(pauseItem)
        let r = NSMenuItem(title: "استئناف التذكير", action: #selector(resumeNow), keyEquivalent: "")
        menu.addItem(r)
        resumeItem = r
        menu.addItem(NSMenuItem.separator())
        menu.addItem(withTitle: "خروج", action: #selector(quit), keyEquivalent: "q")
        for i in menu.items { i.target = self }
        menu.delegate = self
        item.menu = menu
        statusItem = item
    }

    @objc func openMain() { showMain() }
    @objc func showNow() { model.showDhikr(scheduled: false) }
    @objc func pause30() { model.pauseFor(30) }
    @objc func pause60() { model.pauseFor(60) }
    @objc func pause120() { model.pauseFor(120) }
    @objc func pauseTomorrow() { model.pauseUntilTomorrow() }
    @objc func resumeNow() { model.resume() }
    @objc func quit() { NSApp.terminate(nil) }

    func showMain() {
        if window == nil {
            let host = NSHostingView(rootView: MainView().environmentObject(model))
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1080, height: 720),
                             styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView],
                             backing: .buffered, defer: false)
            w.title = "نور الأذكار"
            w.titlebarAppearsTransparent = true
            w.contentView = host
            w.minSize = NSSize(width: 1000, height: 620)
            w.isReleasedWhenClosed = false
            w.delegate = self
            w.center()
            window = w
            applyAppearance()
        }
        NSApp.setActivationPolicy(.regular)
        window?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    func applyAppearance() {
        let th = model.th
        window?.appearance = NSAppearance(named: th.light ? .aqua : .darkAqua)
        window?.backgroundColor = NSColor(srgbRed: th.d.bg.r / 255, green: th.d.bg.g / 255, blue: th.d.bg.b / 255, alpha: 1)
    }

    func windowWillClose(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        if !model.s.trayHintShown {
            model.s.trayHintShown = true
            var d = PopupData()
            d.title = "نور الأذكار"
            d.text = "البرنامج ما زال يعمل — أيقونته في شريط القوائم أعلى الشاشة"
            d.plain = true
            popups.show(d, model: model)
        }
    }
}

extension AppDelegate: NSMenuDelegate {
    func menuWillOpen(_ menu: NSMenu) {
        resumeItem?.isHidden = !model.isPaused
    }
}

@main
struct AzkarNoorMain {
    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.accessory)
        app.run()
        _ = delegate
    }
}

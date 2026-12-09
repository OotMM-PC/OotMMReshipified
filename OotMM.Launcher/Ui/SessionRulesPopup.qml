import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

Popup {
    id: popup

    property var rules
    property var config
    readonly property var traps: rules ? rules.traps : null
    readonly property int rev: rules ? rules.revision : 0
    readonly property bool editable: !!(rules && rules.editable)
    readonly property bool solo: !!(rules && rules.isSolo)
    readonly property bool player: !!(rules && rules.isPlayer)
    readonly property var sections: solo
        ? [["tracker", "Tracker and hints", "DungeonMap"], ["traps", "Traps", "FierceDeityMask"]]
        : [["connection", "Connection", "MoonsTear"], ["tracker", "Tracker and hints", "DungeonMap"],
           ["combat", "PvP", "KokiriSword"], ["deathlink", "Death link", "MajoraMask"],
           ["traps", "Traps", "FierceDeityMask"], ["speed", "Game speed", "OcarinaOfTime"]]
    readonly property string section: rules ? rules.section : "tracker"

    function show(name) {
        const known = sections.some(entry => entry[0] === name)
        rules.open(known ? name : sections[0][0])
        open()
    }

    modal: true
    focus: true
    padding: 0
    closePolicy: Popup.CloseOnEscape
    anchors.centerIn: Overlay.overlay
    width: Math.min(960, Overlay.overlay ? Overlay.overlay.width - 48 : 960)
    height: Math.min(680, Overlay.overlay ? Overlay.overlay.height - 48 : 680)
    onOpened: app.setGameHidden(true)
    Component.onDestruction: if (opened) app.setGameHidden(false)
    onClosed: {
        app.setGameHidden(false)
        if (rules)
            rules.close()
    }

    Overlay.modal: Rectangle {
        color: theme.alpha(theme.bgDeep, 0.78)
    }

    background: BracketFrame {
        bracketColor: theme.accent
        fill: theme.raised
        padding: 0
    }

    component Dot: Rectangle {
        width: 6
        height: 6
        radius: 3
        color: theme.accent
    }

    component RuleSwitch: AbstractButton {
        id: sw
        property bool on: false
        signal flipped(bool value)
        implicitWidth: 38
        implicitHeight: 20
        hoverEnabled: true
        opacity: enabled ? 1 : 0.5
        onClicked: flipped(!on)
        Accessible.role: Accessible.CheckBox
        Accessible.checked: on
        background: Rectangle {
            radius: 10
            color: sw.on ? theme.alpha(theme.accent, 0.35) : theme.field
            border.width: 1
            border.color: sw.on || (sw.hovered && sw.enabled) ? theme.accent : theme.alpha(theme.accent, 0.45)
            Rectangle {
                width: 14
                height: 14
                radius: 7
                y: 2
                x: sw.on ? parent.width - width - 2 : 2
                color: sw.on ? theme.accentBright : theme.dim
                Behavior on x { NumberAnimation { duration: 120 } }
            }
        }
    }

    component RuleRadios: Column {
        id: radios
        property var labels: []
        property var notes: []
        property int current: 0
        signal picked(int index)
        spacing: 2
        Repeater {
            model: radios.labels.length
            delegate: AbstractButton {
                id: radio
                required property int index
                width: radios.width
                implicitHeight: 30
                hoverEnabled: true
                enabled: radios.enabled
                onClicked: radios.picked(index)
                background: Rectangle {
                    radius: 6
                    color: radio.hovered && radio.enabled ? theme.alpha(theme.accent, 0.07) : "transparent"
                }
                contentItem: Row {
                    leftPadding: 8
                    spacing: 9
                    Rectangle {
                        anchors.verticalCenter: parent.verticalCenter
                        width: 16
                        height: 16
                        radius: 8
                        color: theme.field
                        border.width: 1
                        border.color: theme.alpha(theme.accent, radio.enabled ? 0.5 : 0.2)
                        Rectangle {
                            anchors.centerIn: parent
                            width: 8
                            height: 8
                            radius: 4
                            visible: radio.index === radios.current
                            color: radio.enabled ? theme.accent : theme.faint
                        }
                    }
                    Text {
                        anchors.verticalCenter: parent.verticalCenter
                        text: radios.labels[radio.index]
                              + (radios.notes.length > radio.index && radios.notes[radio.index].length > 0
                                 ? "  <font color=\"" + theme.faint + "\">" + radios.notes[radio.index] + "</font>" : "")
                        textFormat: Text.StyledText
                        color: !radio.enabled ? theme.faint : radio.index === radios.current ? theme.accentBright : theme.text
                        font.family: theme.font
                        font.pixelSize: 13
                    }
                }
            }
        }
    }

    component RuleSlider: RowLayout {
        id: slider
        property real value
        property real from
        property real to
        property real step
        property string valueText
        signal moved(real value)
        spacing: 10
        GoldSlider {
            Layout.preferredWidth: 180
            from: slider.from
            to: slider.to
            stepSize: slider.step
            snapMode: Slider.SnapAlways
            value: slider.value
            enabled: slider.enabled
            onMoved: slider.moved(value)
        }
        Text {
            Layout.preferredWidth: 96
            horizontalAlignment: Text.AlignRight
            text: slider.valueText
            color: slider.enabled ? theme.accentBright : theme.faint
            font.family: theme.font
            font.pixelSize: 13
        }
    }

    component RuleRow: Item {
        id: row
        property string name
        property color nameColor: theme.text
        property string description
        property color descriptionColor: theme.dim
        property string offNote
        property string propertyKey
        property string changeKey
        property bool off: false
        property bool stack: false
        default property alias control: holder.data
        Layout.fillWidth: true
        implicitHeight: body.implicitHeight + 24
        GridLayout {
            id: body
            y: 12
            width: parent.width
            columns: row.stack ? 1 : 2
            columnSpacing: 18
            rowSpacing: 8
            opacity: row.off ? 0.5 : 1
            ColumnLayout {
                Layout.fillWidth: true
                spacing: 2
                Row {
                    spacing: 6
                    Text {
                        text: row.name
                        color: row.nameColor
                        font.family: theme.font
                        font.pixelSize: 14
                    }
                    Dot {
                        anchors.verticalCenter: parent.verticalCenter
                        visible: popup.rev >= 0 && row.changeKey.length > 0 && !!popup.rules && popup.rules.isChanged(row.changeKey)
                    }
                }
                Text {
                    Layout.fillWidth: true
                    visible: text.length > 0
                    text: row.off && row.offNote.length > 0 ? row.offNote : row.description
                    wrapMode: Text.WordWrap
                    color: row.descriptionColor
                    font.family: theme.font
                    font.pixelSize: 12
                }
                Text {
                    visible: row.propertyKey.length > 0 && !popup.solo
                    text: "server.properties: " + row.propertyKey
                    color: theme.faint
                    font.family: theme.mono
                    font.pixelSize: 11
                }
            }
            Item {
                id: holder
                Layout.fillWidth: row.stack
                Layout.alignment: Qt.AlignVCenter | Qt.AlignRight
                implicitWidth: childrenRect.width
                implicitHeight: childrenRect.height
            }
        }
        Rectangle {
            anchors.bottom: parent.bottom
            width: parent.width
            height: 1
            color: theme.alpha(theme.accent, 0.1)
        }
    }

    component SectionTitle: ColumnLayout {
        property string title
        property string note
        Layout.fillWidth: true
        spacing: 2
        Text {
            text: parent.title
            color: theme.accentBright
            font.family: theme.font
            font.pixelSize: 15
            font.weight: Font.DemiBold
        }
        Text {
            Layout.fillWidth: true
            Layout.bottomMargin: 6
            text: parent.note
            wrapMode: Text.WordWrap
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }
    }

    component ValueText: Text {
        color: theme.text
        font.family: theme.font
        font.pixelSize: 13
    }

    contentItem: ColumnLayout {
        spacing: 0

        RowLayout {
            Layout.fillWidth: true
            Layout.leftMargin: 20
            Layout.rightMargin: 20
            Layout.topMargin: 16
            Layout.bottomMargin: 12
            spacing: 12

            Text {
                text: popup.player ? "Rules set by the host" : popup.solo ? "Rules" : "Session rules"
                color: theme.accent
                font.family: theme.font
                font.pixelSize: 18
                font.weight: Font.DemiBold
            }

            Text {
                Layout.fillWidth: true
                elide: Text.ElideRight
                text: popup.player ? "Only the host can change these."
                    : popup.solo ? "For games you play solo on this launcher."
                    : "Players get changes as soon as you apply them."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            LinkButton {
                text: "Close"
                onClicked: popup.close()
            }
        }

        Rectangle {
            Layout.fillWidth: true
            height: 1
            color: theme.alpha(theme.accent, 0.18)
        }

        RowLayout {
            Layout.fillWidth: true
            Layout.fillHeight: true
            spacing: 0

            Column {
                Layout.preferredWidth: 190
                Layout.fillHeight: true
                topPadding: 10
                leftPadding: 8
                rightPadding: 8
                spacing: 2

                Repeater {
                    model: popup.sections.length
                    delegate: AbstractButton {
                        id: nav
                        required property int index
                        readonly property var entry: popup.sections[index]
                        readonly property bool current: popup.section === entry[0]
                        width: 174
                        implicitHeight: 36
                        hoverEnabled: true
                        onClicked: popup.rules.section = entry[0]
                        background: Rectangle {
                            radius: 6
                            color: nav.current ? theme.panel : nav.hovered ? theme.alpha(theme.accent, 0.07) : "transparent"
                            border.width: 1
                            border.color: nav.current ? theme.alpha(theme.accent, 0.5) : "transparent"
                        }
                        contentItem: RowLayout {
                            spacing: 9
                            PixelIcon {
                                Layout.leftMargin: 9
                                name: nav.entry[2]
                                Layout.preferredWidth: 22
                                Layout.preferredHeight: 22
                            }
                            Text {
                                Layout.fillWidth: true
                                text: nav.entry[1]
                                color: nav.current ? theme.accentBright : theme.dim
                                font.family: theme.font
                                font.pixelSize: 13
                            }
                            Dot {
                                Layout.rightMargin: 9
                                visible: popup.rev >= 0 && nav.entry[0] !== "connection" && popup.rules.sectionChanged(nav.entry[0])
                            }
                        }
                    }
                }
            }

            Rectangle {
                Layout.fillHeight: true
                width: 1
                color: theme.alpha(theme.accent, 0.18)
            }

            Flickable {
                id: page
                Layout.fillWidth: true
                Layout.fillHeight: true
                contentHeight: pageColumn.implicitHeight + 34
                clip: true
                boundsBehavior: Flickable.StopAtBounds
                ScrollBar.vertical: ScrollBar { }

                ColumnLayout {
                    id: pageColumn
                    x: 22
                    y: 14
                    width: page.width - 44
                    spacing: 0

                    Rectangle {
                        Layout.fillWidth: true
                        Layout.bottomMargin: 8
                        visible: popup.player && popup.section !== "connection"
                        implicitHeight: lockText.implicitHeight + 14
                        radius: 6
                        color: theme.alpha(theme.warning, 0.08)
                        border.width: 1
                        border.color: theme.alpha(theme.warning, 0.35)
                        Text {
                            id: lockText
                            x: 10
                            y: 7
                            width: parent.width - 20
                            wrapMode: Text.WordWrap
                            text: popup.rules && popup.rules.hasRules ? "Set by the host. You can see them but not change them."
                                                                       : "The host's rules arrive once you are connected."
                            color: theme.warning
                            font.family: theme.font
                            font.pixelSize: 12
                        }
                    }

                    ColumnLayout {
                        id: connectionPage
                        Layout.fillWidth: true
                        visible: popup.section === "connection"
                        spacing: 0

                        SectionTitle {
                            title: "Connection"
                            note: popup.rules && popup.rules.inSession
                                  ? "How this launcher takes part in the session. End the session to change these."
                                  : "How this launcher takes part in the session. These are yours, not shared rules."
                        }

                        readonly property bool live: !!(popup.config && popup.rules && !popup.rules.inSession)

                        RuleRow {
                            name: "Host the relay on this machine"
                            description: "Others join your address. Turn off to join someone else."
                            RuleSwitch {
                                enabled: connectionPage.live
                                on: !!(popup.rules && popup.rules.hostRelay)
                                onFlipped: value => popup.config.hostRelay = value
                            }
                        }

                        RuleRow {
                            visible: !!(popup.rules && popup.rules.hostRelay)
                            name: "Port"
                            description: "Players join on this port."
                            propertyKey: "port"
                            Field {
                                width: 90
                                enabled: connectionPage.live
                                text: popup.rules ? popup.rules.relayPortText : ""
                                validator: IntValidator { bottom: 1; top: 65535 }
                                onEditingFinished: popup.config.relayPort = parseInt(text)
                            }
                        }

                        RuleRow {
                            visible: !!(popup.rules && !popup.rules.hostRelay)
                            name: "Server address"
                            description: "Host name or IP and port."
                            Field {
                                width: 200
                                enabled: connectionPage.live
                                placeholderText: "192.168.1.20:42801"
                                text: popup.rules ? popup.rules.multiworldAddress : ""
                                onEditingFinished: popup.config.multiworldAddress = text
                            }
                        }

                        RuleRow {
                            name: "Player name"
                            description: "The name other players see for you."
                            Field {
                                width: 160
                                enabled: connectionPage.live
                                text: popup.rules ? popup.rules.playerName : ""
                                onEditingFinished: popup.config.playerName = text
                            }
                        }
                    }

                    ColumnLayout {
                        id: trackerPage
                        Layout.fillWidth: true
                        visible: popup.section === "tracker"
                        spacing: 0

                        readonly property bool trackerOff: popup.rev >= 0 && !!popup.rules && popup.rules.tracker === 0

                        SectionTitle {
                            title: "Tracker and hints"
                            note: "What the tracker shows each player. Each game follows its own Stone of Agony."
                        }

                        RuleRow {
                            name: "Tracker"
                            stack: true
                            propertyKey: "tracker"
                            changeKey: "tracker"
                            RuleRadios {
                                width: parent.width
                                enabled: popup.editable
                                labels: popup.rules ? Array.from({ length: popup.rules.trackerCount }, (_, i) => popup.rules.trackerLabel(i)) : []
                                notes: ["Tracker tab is hidden. Checks are still reported."]
                                current: popup.rev >= 0 && popup.rules ? popup.rules.tracker : 0
                                onPicked: index => popup.rules.tracker = index
                            }
                        }

                        RuleRow {
                            name: "Check info"
                            description: "Gossip hints and contents filters never mix: contents filters show exactly where items are, which would make hints pointless."
                            offNote: "Turn the tracker on first."
                            off: trackerPage.trackerOff
                            stack: true
                            propertyKey: "check-info"
                            changeKey: "info"
                            RuleRadios {
                                width: parent.width
                                enabled: popup.editable && !trackerPage.trackerOff
                                labels: popup.rules ? Array.from({ length: popup.rules.checkInfoCount }, (_, i) => popup.rules.checkInfoLabel(i)) : []
                                notes: ["", "learned as players read stones", "", "", ""]
                                current: popup.rev >= 0 && popup.rules ? popup.rules.checkInfo : 0
                                onPicked: index => popup.rules.checkInfo = index
                            }
                        }

                        RuleRow {
                            name: "Discovered areas only"
                            description: "The tracker's Current area only follows entrances a player has gone through, for its grottos and interiors and for nearby areas. Entrances the seed does not shuffle always count."
                            offNote: "Turn the tracker on first."
                            off: trackerPage.trackerOff
                            propertyKey: "discovered-areas"
                            changeKey: "areas"
                            RuleSwitch {
                                enabled: popup.editable && !trackerPage.trackerOff
                                on: popup.rev >= 0 && !!popup.rules && popup.rules.discoveredAreas
                                onFlipped: value => popup.rules.discoveredAreas = value
                            }
                        }

                        RuleRow {
                            visible: !popup.solo
                            name: "Cross-world hints"
                            nameColor: theme.hint
                            description: "Hints a player reads about someone else's world are sent to that player."
                            offNote: "Only when Check info uses gossip hints."
                            off: trackerPage.trackerOff || !(popup.rev >= 0 && !!popup.rules && popup.rules.usesHints)
                            propertyKey: "cross-world-hints"
                            changeKey: "cross"
                            RuleSwitch {
                                enabled: popup.editable && !(trackerPage.trackerOff || !popup.rules.usesHints)
                                on: popup.rev >= 0 && !!popup.rules && popup.rules.crossWorldHints
                                onFlipped: value => popup.rules.crossWorldHints = value
                            }
                        }

                        RuleRow {
                            visible: !popup.solo
                            name: "Requirement buttons"
                            description: "The \"?\" on a check row that lists what the check itself needs."
                            offNote: "Turn the tracker on first."
                            off: trackerPage.trackerOff
                            propertyKey: "hints"
                            changeKey: "hints"
                            RuleSwitch {
                                enabled: popup.editable && !trackerPage.trackerOff
                                on: popup.rev >= 0 && !!popup.rules && popup.rules.hints
                                onFlipped: value => popup.rules.hints = value
                            }
                        }

                        RuleRow {
                            visible: !popup.solo
                            name: "Entrance map"
                            description: "The Map tab, marking each shuffled entrance once a player goes through it."
                            propertyKey: "entrance-map"
                            changeKey: "map"
                            RuleSwitch {
                                enabled: popup.editable
                                on: popup.rev >= 0 && !!popup.rules && popup.rules.entranceMap
                                onFlipped: value => popup.rules.entranceMap = value
                            }
                        }
                    }

                    ColumnLayout {
                        id: combatPage
                        Layout.fillWidth: true
                        visible: popup.section === "combat"
                        spacing: 0

                        readonly property bool pvpOff: !(popup.rev >= 0 && !!popup.rules && popup.rules.pvp)

                        SectionTitle {
                            title: "PvP"
                            note: "Players in different teams can fight. Shields block, heavy attacks knock down, and fire, ice and light arrows burn, freeze and shock."
                        }

                        RuleRow {
                            name: "PvP"
                            description: "Let players hurt each other."
                            propertyKey: "pvp"
                            changeKey: "pvp"
                            RuleSwitch {
                                enabled: popup.editable
                                on: !combatPage.pvpOff
                                onFlipped: value => popup.rules.pvp = value
                            }
                        }

                        RuleRow {
                            name: "Damage"
                            description: "At 100% a Master Sword slash costs one heart."
                            offNote: "Turn on PvP first."
                            off: combatPage.pvpOff
                            propertyKey: "pvp-damage"
                            changeKey: "pvpDamage"
                            RuleSlider {
                                enabled: popup.editable && !combatPage.pvpOff
                                from: 10
                                to: 300
                                step: 10
                                value: popup.rev >= 0 && popup.rules ? popup.rules.pvpDamage : 100
                                valueText: (popup.rev >= 0 && popup.rules ? popup.rules.pvpDamage : 100) + "%"
                                onMoved: value => popup.rules.pvpDamage = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Friendly fire"
                            description: "PvP also hits teammates."
                            offNote: "Turn on PvP first."
                            off: combatPage.pvpOff
                            propertyKey: "friendly-fire"
                            changeKey: "ff"
                            RuleSwitch {
                                enabled: popup.editable && !combatPage.pvpOff
                                on: popup.rev >= 0 && !!popup.rules && popup.rules.friendlyFire
                                onFlipped: value => popup.rules.friendlyFire = value
                            }
                        }
                    }

                    ColumnLayout {
                        Layout.fillWidth: true
                        visible: popup.section === "deathlink"
                        spacing: 0

                        SectionTitle {
                            title: "Death link"
                            note: "Whether one player's death takes others with them."
                        }

                        RuleRow {
                            name: "Death link"
                            stack: true
                            propertyKey: "death-link"
                            changeKey: "deathLink"
                            RuleRadios {
                                width: parent.width
                                enabled: popup.editable
                                labels: ["Off", "Team", "Global"]
                                notes: ["nobody dies for someone else", "teammates die together", "when anyone dies, everyone dies"]
                                current: popup.rev >= 0 && popup.rules ? popup.rules.deathLink : 0
                                onPicked: index => popup.rules.deathLink = index
                            }
                        }
                    }

                    ColumnLayout {
                        Layout.fillWidth: true
                        visible: popup.section === "traps"
                        spacing: 0

                        SectionTitle {
                            title: "Traps"
                            note: popup.solo ? "How hard traps hit. The defaults are the original values."
                                             : "How hard traps hit every player. The defaults are the original values."
                        }

                        RuleRow {
                            name: "Ice break-out effort"
                            description: "How much mashing it takes to break free."
                            propertyKey: "trap-ice-breakout"
                            RuleSlider {
                                enabled: popup.editable
                                from: 25
                                to: 400
                                step: 25
                                value: popup.traps ? popup.traps.iceBreakoutPercent : 100
                                valueText: popup.traps ? popup.traps.iceBreakoutText : ""
                                onMoved: value => popup.traps.iceBreakoutPercent = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Ice trap damage"
                            description: "Health lost while frozen, against the original drain."
                            propertyKey: "trap-ice-damage"
                            RuleSlider {
                                enabled: popup.editable
                                from: 0
                                to: 1000
                                step: 25
                                value: popup.traps ? popup.traps.iceDamagePercent : 100
                                valueText: popup.traps ? popup.traps.iceDamageText : ""
                                onMoved: value => popup.traps.iceDamagePercent = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Fire trap damage"
                            description: "Health lost while burning."
                            propertyKey: "trap-fire-damage"
                            RuleSlider {
                                enabled: popup.editable
                                from: 0
                                to: 1000
                                step: 25
                                value: popup.traps ? popup.traps.fireDamagePercent : 100
                                valueText: popup.traps ? popup.traps.fireDamageText : ""
                                onMoved: value => popup.traps.fireDamagePercent = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Fire trap burn"
                            description: "Longest time Link stays on fire."
                            propertyKey: "trap-fire-seconds"
                            RuleSlider {
                                enabled: popup.editable
                                from: 0
                                to: 30
                                step: 0.5
                                value: popup.traps ? popup.traps.fireSeconds : 10
                                valueText: popup.traps ? popup.traps.fireSecondsText : ""
                                onMoved: value => popup.traps.fireSeconds = value
                            }
                        }

                        RuleRow {
                            name: "Shock trap damage"
                            description: "Health lost while shocked."
                            propertyKey: "trap-shock-damage"
                            RuleSlider {
                                enabled: popup.editable
                                from: 0
                                to: 1000
                                step: 25
                                value: popup.traps ? popup.traps.shockDamagePercent : 100
                                valueText: popup.traps ? popup.traps.shockDamageText : ""
                                onMoved: value => popup.traps.shockDamagePercent = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Shock trap length"
                            description: "How long the shock holds Link."
                            propertyKey: "trap-shock-seconds"
                            RuleSlider {
                                enabled: popup.editable
                                from: 0.5
                                to: 10
                                step: 0.5
                                value: popup.traps ? popup.traps.shockSeconds : 1
                                valueText: popup.traps ? popup.traps.shockSecondsText : ""
                                onMoved: value => popup.traps.shockSeconds = value
                            }
                        }

                        RuleRow {
                            name: "Knockback distances"
                            description: popup.traps && popup.traps.knockbackError.length > 0
                                         ? popup.traps.knockbackError
                                         : "Chance and distance pairs, e.g. 25:200, 50:60-120. Link is about 50 units tall."
                            descriptionColor: popup.traps && popup.traps.knockbackError.length > 0 ? theme.warning : theme.dim
                            propertyKey: "trap-knockback"
                            Field {
                                id: knockbackField
                                width: 200
                                enabled: popup.editable
                                font.family: theme.mono
                                placeholderText: "100:0-600"
                                onTextEdited: popup.traps.knockbackText = text
                                Component.onCompleted: text = popup.traps ? popup.traps.knockbackText : ""

                                Connections {
                                    target: popup
                                    function onTrapsChanged() {
                                        knockbackField.text = popup.traps ? popup.traps.knockbackText : ""
                                    }
                                }
                            }
                        }
                    }

                    ColumnLayout {
                        id: speedPage
                        Layout.fillWidth: true
                        visible: popup.section === "speed"
                        spacing: 0

                        readonly property bool speedOff: !(popup.rev >= 0 && !!popup.rules && popup.rules.timerEnabled)

                        SectionTitle {
                            title: "Game speed"
                            note: "The speed slider on each player's Session tab."
                        }

                        RuleRow {
                            name: "Let players change game speed"
                            propertyKey: "timer-enabled"
                            changeKey: "speed"
                            RuleSwitch {
                                enabled: popup.editable
                                on: !speedPage.speedOff
                                onFlipped: value => popup.rules.timerEnabled = value
                            }
                        }

                        RuleRow {
                            name: "Slowest"
                            description: "Lowest speed allowed."
                            offNote: "Game speed is fixed at 100%."
                            off: speedPage.speedOff
                            propertyKey: "timer-min"
                            changeKey: "speedMin"
                            RuleSlider {
                                enabled: popup.editable && !speedPage.speedOff
                                from: 0
                                to: 100
                                step: 5
                                value: popup.rev >= 0 && popup.rules ? popup.rules.timerMin : 0
                                valueText: (popup.rev >= 0 && popup.rules ? popup.rules.timerMin : 0) + "%"
                                onMoved: value => popup.rules.timerMin = Math.round(value)
                            }
                        }

                        RuleRow {
                            name: "Fastest"
                            description: "Highest speed allowed."
                            offNote: "Game speed is fixed at 100%."
                            off: speedPage.speedOff
                            propertyKey: "timer-max"
                            changeKey: "speedMax"
                            RuleSlider {
                                enabled: popup.editable && !speedPage.speedOff
                                from: 100
                                to: 1000
                                step: 25
                                value: popup.rev >= 0 && popup.rules ? popup.rules.timerMax : 250
                                valueText: (popup.rev >= 0 && popup.rules ? popup.rules.timerMax : 250) + "%"
                                onMoved: value => popup.rules.timerMax = Math.round(value)
                            }
                        }
                    }
                }
            }
        }

        Rectangle {
            Layout.fillWidth: true
            height: 1
            visible: popup.editable
            color: theme.alpha(theme.accent, 0.18)
        }

        RowLayout {
            Layout.fillWidth: true
            Layout.leftMargin: 20
            Layout.rightMargin: 20
            Layout.topMargin: 12
            Layout.bottomMargin: 12
            visible: popup.editable
            spacing: 10

            Text {
                Layout.fillWidth: true
                text: popup.rev >= 0 && popup.rules && popup.rules.dirty ? "Unapplied changes." : "No changes."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            LinkButton {
                visible: popup.section !== "connection"
                text: "Reset this page"
                onClicked: popup.rules.resetPage()
            }

            GoldButton {
                text: "Cancel"
                onClicked: popup.close()
            }

            GoldButton {
                filled: true
                text: "Apply"
                enabled: popup.rev >= 0 && !!popup.rules && popup.rules.canApply
                onClicked: popup.rules.apply()
            }
        }
    }
}

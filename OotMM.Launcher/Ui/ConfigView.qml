import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

Item {
    id: view

    property var vm
    readonly property var trapsVm: vm ? vm.traps : null

    Flickable {
        anchors.fill: parent
        contentHeight: column.implicitHeight + 56
        clip: true
        boundsBehavior: Flickable.StopAtBounds
        ScrollBar.vertical: ScrollBar { }

        ColumnLayout {
            id: column
            width: Math.min(view.width - 48, 1040)
            x: (view.width - width) / 2
            y: Math.max(28, (view.height - implicitHeight) / 2)
            spacing: 14

            BracketFrame {
                Layout.fillWidth: true
                implicitHeight: 112
                fill: "#1C150B"
                padding: 20

                RowLayout {
                    anchors.fill: parent
                    spacing: 18

                    Triforce {
                        Layout.preferredWidth: 52
                        Layout.preferredHeight: 46
                    }

                    ColumnLayout {
                        id: titleColumn
                        Layout.fillWidth: true
                        Layout.minimumWidth: implicitWidth
                        spacing: 2

                        Text {
                            text: "OoTMM PC"
                            color: theme.accentBright
                            font.family: theme.font
                            font.pixelSize: 34
                            font.weight: Font.DemiBold
                        }

                        Text {
                            text: "OCARINA OF TIME  ×  MAJORA'S MASK"
                            color: theme.dim
                            font.family: theme.font
                            font.pixelSize: 12
                            font.letterSpacing: 3
                        }
                    }

                    ColumnLayout {
                        id: seedColumn

                        readonly property real room: Math.max(160, parent.width - titleColumn.implicitWidth - 52 - 52 - 3 * 18)

                        Layout.alignment: Qt.AlignRight | Qt.AlignVCenter
                        Layout.maximumWidth: room
                        spacing: 1

                        Text {
                            Layout.alignment: Qt.AlignRight
                            text: "Quest seed"
                            color: theme.dim
                            font.family: theme.font
                            font.pixelSize: 12
                        }

                        Text {
                            Layout.alignment: Qt.AlignRight
                            Layout.maximumWidth: seedColumn.room
                            text: view.vm.hasSeed ? view.vm.seedTitle : "No seed chosen"
                            color: view.vm.hasSeed ? theme.success : theme.faint
                            font.family: theme.font
                            font.pixelSize: 22
                            fontSizeMode: Text.HorizontalFit
                            minimumPixelSize: 15
                            elide: Text.ElideMiddle
                            horizontalAlignment: Text.AlignRight

                            ToolTip.visible: seedHover.hovered && view.vm.seedPath.length > 0
                            ToolTip.text: view.vm.seedTitle + "\nID " + view.vm.seedId + "\n" + view.vm.seedPath

                            HoverHandler {
                                id: seedHover
                            }
                        }

                        Row {
                            Layout.alignment: Qt.AlignRight
                            spacing: 6

                            Text {
                                width: Math.min(implicitWidth, Math.max(40, seedColumn.room - changeSeed.implicitWidth - 6))
                                visible: view.vm.hasSeed
                                text: view.vm.seedDescription + "  ·"
                                elide: Text.ElideRight
                                color: theme.dim
                                font.family: theme.font
                                font.pixelSize: 13
                            }

                            LinkButton {
                                id: changeSeed
                                text: view.vm.hasSeed ? "change" : "choose a seed"
                                onClicked: view.vm.browseSeed()
                            }
                        }
                    }

                    PixelIcon {
                        name: "MajoraMask"
                        smooth: true
                        mipmap: true
                        Layout.preferredWidth: 52
                        Layout.preferredHeight: 52
                    }
                }
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.hasSeedError
                horizontalAlignment: Text.AlignRight
                wrapMode: Text.WordWrap
                text: view.vm.seedError
                color: theme.error
                font.family: theme.font
                font.pixelSize: 13
            }

            RowLayout {
                Layout.fillWidth: true
                spacing: 14

                GameTile {
                    Layout.fillWidth: true
                    Layout.preferredWidth: 1
                    Layout.alignment: Qt.AlignTop
                    card: view.vm.ootCard
                    onOpenMods: {
                        mods.card = view.vm.ootCard
                        mods.open()
                    }
                    onOpenModels: {
                        models.isOot = true
                        models.open()
                    }
                }

                GameTile {
                    Layout.fillWidth: true
                    Layout.preferredWidth: 1
                    Layout.alignment: Qt.AlignTop
                    card: view.vm.mmCard
                    onOpenMods: {
                        mods.card = view.vm.mmCard
                        mods.open()
                    }
                    onOpenModels: {
                        models.isOot = false
                        models.open()
                    }
                }
            }

            Flow {
                id: rules
                readonly property bool setsRules: !view.vm.showMultiworld || view.vm.hostRelay
                Layout.fillWidth: true
                spacing: 8

                PixelIcon {
                    visible: view.vm.showMultiworld
                    name: "MoonsTear"
                    width: 28
                    height: 28
                }

                Chip {
                    visible: view.vm.showMultiworld
                    text: (view.vm.hostRelay ? "Hosting on port " + view.vm.relayPort
                                             : "Joining " + (view.vm.multiworldAddress.length > 0 ? view.vm.multiworldAddress : "a relay")) + "  ✎"
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Change whether this machine hosts the relay, and its port or address."
                    onClicked: relay.open()
                }

                Chip {
                    visible: view.vm.showMultiworld
                    text: (view.vm.playerName.length > 0 ? view.vm.playerName : "Set player name") + "  ✎"
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "The name other players see for you."
                    onClicked: relay.open()
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay
                    text: "PvP"
                    lit: view.vm.hostPvp
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Server rule: players in different teams can fight. Shields block, heavy attacks knock down, and fire, ice and light arrows burn, freeze and shock."
                    onClicked: view.vm.hostPvp = !view.vm.hostPvp
                }

                Chip {
                    readonly property var steps: [50, 100, 150, 200, 300]
                    visible: view.vm.showMultiworld && view.vm.hostRelay && view.vm.hostPvp
                    text: "PvP damage: " + view.vm.hostPvpDamage + "%"
                    lit: view.vm.hostPvpDamage !== 100
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Server rule: how hard PvP hits land. At 100% a Master Sword slash costs one heart. Click to change."
                    onClicked: {
                        const next = steps.findIndex(step => step > view.vm.hostPvpDamage)
                        view.vm.hostPvpDamage = steps[next < 0 ? 0 : next]
                    }
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay
                    text: "Friendly fire"
                    lit: view.vm.hostFriendlyFire
                    enabled: view.vm.hostPvp
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: view.vm.hostPvp ? "Server rule: PvP also hits teammates." : "Turn on PvP first."
                    onClicked: view.vm.hostFriendlyFire = !view.vm.hostFriendlyFire
                }

                Chip {
                    id: trackerChip
                    readonly property var names: ["Off", "Current area", "Area, then game", "Nothing, then area",
                                                  "Nothing, then game", "Whole game"]
                    readonly property var choices: ["Off", "Current area only",
                                                    "Current area; the whole game after that game's Stone of Agony",
                                                    "Nothing until that game's Stone of Agony, then current area",
                                                    "Nothing until that game's Stone of Agony, then the whole game",
                                                    "The whole game from the start"]
                    visible: rules.setsRules
                    text: "Tracker: " + names[view.vm.hostTrackerPreset] + "  ✎"
                    lit: view.vm.hostTrackerPreset !== 2
                    ToolTip.visible: hovered && !trackerMenu.visible
                    ToolTip.delay: 500
                    ToolTip.text: (view.vm.showMultiworld ? "Server rule: which" : "Which") + " checks the tracker lists. " + choices[view.vm.hostTrackerPreset] + "."
                    onClicked: trackerMenu.popup(trackerChip, 0, trackerChip.height)

                    RulePicker {
                        id: trackerMenu
                        choices: trackerChip.choices
                        current: view.vm.hostTrackerPreset
                        onPicked: index => view.vm.hostTrackerPreset = index
                    }
                }

                Chip {
                    id: checkInfoChip
                    readonly property var names: ["Off", "Gossip hints", "Hints, then the stone", "After the stone", "Always"]
                    readonly property var choices: ["Off", "Gossip hints only",
                                                    "Gossip hints, then contents filters after that game's Stone of Agony",
                                                    "Contents filters after that game's Stone of Agony",
                                                    "Contents filters always"]
                    visible: rules.setsRules
                    text: "Check info: " + names[view.vm.hostCheckInfo] + "  ✎"
                    lit: view.vm.hostCheckInfo !== 1
                    ToolTip.visible: hovered && !checkInfoMenu.visible
                    ToolTip.delay: 500
                    ToolTip.text: (view.vm.showMultiworld ? "Server rule: what" : "What") + " the tracker tells about what checks hold. " + choices[view.vm.hostCheckInfo] + "."
                    onClicked: checkInfoMenu.popup(checkInfoChip, 0, checkInfoChip.height)

                    RulePicker {
                        id: checkInfoMenu
                        choices: checkInfoChip.choices
                        current: view.vm.hostCheckInfo
                        onPicked: index => view.vm.hostCheckInfo = index
                    }
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay && (view.vm.hostCheckInfo === 1 || view.vm.hostCheckInfo === 2)
                    text: "Shared hints"
                    lit: view.vm.hostCrossWorldHints
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Server rule: a gossip hint about another player's world is also given to that player, now or when they next join."
                    onClicked: view.vm.hostCrossWorldHints = !view.vm.hostCrossWorldHints
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay
                    text: "Entrance map"
                    lit: view.vm.hostEntranceMap
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Server rule: players may use the Map tab, which marks each shuffled entrance once they have gone through it. Turn off to make everyone remember their own routes."
                    onClicked: view.vm.hostEntranceMap = !view.vm.hostEntranceMap
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay
                    text: "Hints"
                    lit: view.vm.hostHints
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Server rule: players may turn on hint buttons in the tracker, which show what a check requires. Turn off to keep everyone working it out themselves."
                    onClicked: view.vm.hostHints = !view.vm.hostHints
                }

                Chip {
                    visible: view.vm.showMultiworld && view.vm.hostRelay
                    text: ["Death link: Off", "Death link: Team", "Death link: Global"][view.vm.hostDeathLink]
                    lit: view.vm.hostDeathLink !== 0
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: ["Server rule: players never die because someone else died. Click for Team.",
                                   "Server rule: teammates die together. Click for Global.",
                                   "Server rule: when any player dies, everyone dies. Click for Off."][view.vm.hostDeathLink]
                    onClicked: view.vm.hostDeathLink = (view.vm.hostDeathLink + 1) % 3
                }

                Chip {
                    visible: rules.setsRules
                    text: (view.trapsVm ? view.trapsVm.summary : "Traps") + "  ✎"
                    lit: !!(view.trapsVm && !view.trapsVm.isOriginal)
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: view.vm.showMultiworld ? "Server rule: how hard traps hit every player in the session."
                                                         : "How hard traps hit. The defaults are the original values."
                    onClicked: trapsPopup.open()
                }

                Text {
                    visible: view.vm.showMultiworld && !view.vm.hostRelay
                    height: 28
                    verticalAlignment: Text.AlignVCenter
                    text: "Rules are set by the host"
                    color: theme.dim
                    font.family: theme.font
                    font.pixelSize: 12
                }
            }

            Text {
                Layout.fillWidth: true
                visible: text.length > 0
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: view.vm.statusMessage
                color: theme.warning
                font.family: theme.font
                font.pixelSize: 13
            }

            Repeater {
                model: view.vm.validationErrors

                delegate: Text {
                    required property var modelData
                    Layout.fillWidth: true
                    horizontalAlignment: Text.AlignHCenter
                    wrapMode: Text.WordWrap
                    text: modelData
                    color: theme.error
                    font.family: theme.font
                    font.pixelSize: 13
                }
            }

            Rectangle {
                Layout.alignment: Qt.AlignHCenter
                Layout.topMargin: 4
                implicitWidth: launch.implicitWidth + 10
                implicitHeight: launch.implicitHeight + 10
                radius: 13
                color: "transparent"
                border.width: 1
                border.color: theme.alpha(theme.accent, 0.4)

                Button {
                    id: launch
                    anchors.centerIn: parent
                    implicitWidth: 340
                    implicitHeight: 48
                    enabled: !view.vm.isSetupInProgress
                    hoverEnabled: true
                    onClicked: view.vm.launch()

                    contentItem: Item {
                        Row {
                            anchors.centerIn: parent
                            spacing: 12

                            PixelIcon {
                                name: "MasterSword"
                                width: 26
                                height: 26
                                anchors.verticalCenter: parent.verticalCenter
                            }

                            Text {
                                anchors.verticalCenter: parent.verticalCenter
                                text: view.vm.launchButtonText
                                color: launch.enabled ? theme.accentInk : theme.dim
                                font.family: theme.font
                                font.pixelSize: 18
                                font.weight: Font.DemiBold
                            }
                        }
                    }

                    background: Rectangle {
                        radius: 9
                        color: !launch.enabled ? theme.raised
                             : launch.down ? theme.accent
                             : launch.hovered ? theme.accentBright : theme.accent
                        border.width: 1.5
                        border.color: launch.enabled ? theme.accentBright : theme.alpha(theme.accent, 0.3)
                    }
                }
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.showSetupHint
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: "First-time setup: each game extracts its ROM assets, then the launcher builds the shared OoTMM gameplay assets."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            Text {
                Layout.fillWidth: true
                visible: view.vm.showMqHint
                horizontalAlignment: Text.AlignHCenter
                wrapMode: Text.WordWrap
                text: "This seed uses Master Quest dungeons, so an OoT Master Quest ROM is also needed."
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }

            Row {
                Layout.alignment: Qt.AlignHCenter
                spacing: 8

                Text {
                    text: "Settings save to launcher.ui.json next to the launcher ·"
                    color: theme.faint
                    font.family: theme.font
                    font.pixelSize: 12
                }

                LinkButton {
                    text: "Preview the in-game sidebar"
                    font.pixelSize: 12
                    onClicked: view.vm.previewRuntime()
                }
            }
        }
    }

    ModsPopup {
        id: mods
    }

    ModelsPopup {
        id: models
        config: view.vm
    }

    RelayPopup {
        id: relay
        config: view.vm
    }

    TrapsPopup {
        id: trapsPopup
        traps: view.trapsVm
        shared: view.vm.showMultiworld
    }
}

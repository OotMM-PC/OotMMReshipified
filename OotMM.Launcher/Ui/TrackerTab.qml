import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Layouts

ColumnLayout {
    id: tab

    property var vm

    spacing: 8

    Rectangle {
        Layout.fillWidth: true
        implicitHeight: 24
        radius: 6
        color: theme.bgDeep
        border.width: 1
        border.color: theme.alpha(theme.accent, 0.35)
        clip: true

        Rectangle {
            width: Math.max(0, (parent.width - 2) * (tab.vm ? tab.vm.collectedFraction : 0))
            height: parent.height - 2
            x: 1
            y: 1
            radius: 5
            color: theme.alpha(theme.accent, 0.75)
        }

        Text {
            anchors.centerIn: parent
            text: tab.vm ? tab.vm.summaryText : ""
            color: theme.text
            style: Text.Outline
            styleColor: theme.bgDeep
            font.family: theme.font
            font.pixelSize: 12
            font.weight: Font.DemiBold
        }
    }

    readonly property bool tracking: !!(tab.vm && tab.vm.hasView)

    Text {
        Layout.fillWidth: true
        visible: !tab.tracking
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.waitingText : ""
        color: theme.dim
        font.family: theme.font
        font.pixelSize: 12
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.inLogicText : ""
        color: theme.success
        font.family: theme.font
        font.pixelSize: 12
    }

    Repeater {
        model: tab.vm && tab.vm.noticeText.length > 0 ? tab.vm.noticeText.split("\n") : []

        delegate: RowLayout {
            required property var modelData
            Layout.fillWidth: true
            spacing: 6

            PixelIcon {
                Layout.alignment: Qt.AlignTop
                name: "LensOfTruth"
                Layout.preferredWidth: 16
                Layout.preferredHeight: 16
            }

            Text {
                Layout.fillWidth: true
                wrapMode: Text.WordWrap
                text: modelData
                textFormat: Text.PlainText
                color: theme.dim
                font.family: theme.font
                font.pixelSize: 12
            }
        }
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking && !!(tab.vm && tab.vm.showStuckNote)
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.stuckNote : ""
        color: theme.warning
        font.family: theme.font
        font.pixelSize: 12
    }

    Field {
        id: search
        visible: tab.tracking
        Layout.fillWidth: true
        rightPadding: clear.visible ? clear.width + 12 : 9
        placeholderText: "Search checks (Ctrl+F)"
        text: tab.vm ? tab.vm.filterText : ""
        onTextEdited: tab.vm.filterText = text
        onAccepted: focus = false
        Keys.onEscapePressed: {
            tab.vm.filterText = ""
            focus = false
        }

        LinkButton {
            id: clear
            anchors.right: parent.right
            anchors.rightMargin: 9
            anchors.verticalCenter: parent.verticalCenter
            visible: search.text.length > 0
            text: "✕"
            ToolTip.visible: hovered
            ToolTip.delay: 500
            ToolTip.text: "Clear the search"
            onClicked: {
                tab.vm.filterText = ""
                search.forceActiveFocus()
            }
        }
    }

    Shortcut {
        sequences: [StandardKey.Find]
        onActivated: {
            search.forceActiveFocus()
            search.selectAll()
        }
    }

    RowLayout {
        Layout.fillWidth: true
        visible: tab.tracking
        spacing: 10

        GoldCombo {
            Layout.preferredWidth: 140
            visible: !!(tab.vm && tab.vm.showViewPicker)
            model: tab.vm ? tab.vm.viewLabels.split("|") : []
            currentIndex: tab.vm ? tab.vm.viewIndex : -1
            onActivated: index => tab.vm.viewIndex = index
        }

        Text {
            Layout.preferredWidth: 140
            visible: !!(tab.vm && !tab.vm.showViewPicker)
            text: tab.vm ? tab.vm.viewLabel : ""
            color: theme.text
            elide: Text.ElideRight
            font.family: theme.font
            font.pixelSize: 13
        }

        GoldCheck {
            text: "Hide collected"
            wrap: false
            on: tab.vm ? tab.vm.hideCollected : true
            onFlipped: value => tab.vm.hideCollected = value
        }

        GoldCheck {
            text: "In logic"
            wrap: false
            on: tab.vm ? tab.vm.onlyInLogic : true
            ToolTip.visible: hovered
            ToolTip.delay: 500
            ToolTip.text: "Only checks reachable with your current items, per the seed's logic."
            onFlipped: value => tab.vm.onlyInLogic = value
        }
    }

    component ContentFilter: RowLayout {
        id: filter

        property string tag
        property color tagTint
        property color tagText
        property color tint
        property color bright: theme.accentBright
        property color ink: theme.goldInk
        property string summaryText: ""
        property string labels
        property string bits
        property int selected
        readonly property var choices: labels.split("|")
        readonly property var choiceBits: bits.split("|").map(Number)
        signal picked(int mask)
        signal commanded(int bit)

        onVisibleChanged: if (!visible) combo.popup.close()

        function chosen(index) {
            return index === 0 ? selected === 0 : choiceBits[index] > 0 && (selected & (1 << choiceBits[index])) !== 0
        }

        function toggle(index) {
            if (choiceBits[index] < 0) {
                combo.popup.close()
                commanded(choiceBits[index])
            } else {
                picked(index === 0 ? 0 : selected ^ (1 << choiceBits[index]))
            }
        }

        function summary() {
            const names = []
            for (let i = 1; i < choices.length; i++) {
                if (chosen(i))
                    names.push(choices[i].replace(/ \(\d+\)$/, ""))
            }
            return names.length > 0 ? names.join(", ") : choices[0]
        }

        Layout.fillWidth: true
        spacing: 8

        Rectangle {
            implicitWidth: 38
            implicitHeight: 20
            radius: 4
            color: theme.alpha(filter.tagTint, 0.16)

            Text {
                anchors.centerIn: parent
                text: filter.tag
                color: filter.tagText
                font.family: theme.font
                font.pixelSize: 10
            }
        }

        GoldCombo {
            id: combo
            Layout.fillWidth: true
            tint: filter.tint
            model: filter.choices
            displayText: filter.summaryText.length > 0 ? filter.summaryText : filter.summary()
            onActivated: index => {
                if (popup.visible)
                    filter.toggle(index)
            }

            delegate: Item {
                id: choice
                required property int index
                required property var modelData
                readonly property bool command: filter.choiceBits[index] < 0
                width: combo.width
                height: command ? 35 : 28

                Accessible.role: command ? Accessible.MenuItem : Accessible.CheckBox
                Accessible.name: modelData
                Accessible.checkable: !command
                Accessible.checked: filter.chosen(index)
                Accessible.onToggleAction: filter.toggle(index)
                Accessible.onPressAction: filter.toggle(index)

                Rectangle {
                    visible: choice.command
                    y: 3
                    width: parent.width
                    height: 1
                    color: theme.alpha(combo.tint, 0.25)
                }

                Rectangle {
                    anchors.fill: parent
                    anchors.topMargin: choice.command ? 7 : 0
                    color: hover.containsMouse || combo.highlightedIndex === choice.index
                           ? theme.alpha(combo.tint, 0.15) : "transparent"
                }

                GoldCheck {
                    visible: !choice.command
                    anchors.verticalCenter: parent.verticalCenter
                    x: 8
                    width: parent.width - 16
                    text: choice.modelData
                    tint: combo.tint
                    ink: filter.ink
                    on: filter.chosen(choice.index)
                    wrap: false
                    focusPolicy: Qt.NoFocus
                }

                Text {
                    visible: choice.command
                    x: 10
                    y: 7
                    width: parent.width - 20
                    height: 28
                    text: choice.modelData
                    color: filter.bright
                    elide: Text.ElideRight
                    verticalAlignment: Text.AlignVCenter
                    font.family: theme.font
                    font.pixelSize: 13
                }

                MouseArea {
                    id: hover
                    anchors.fill: parent
                    hoverEnabled: true
                    onClicked: filter.toggle(choice.index)
                }
            }
        }
    }

    ContentFilter {
        visible: tab.tracking && !!(tab.vm && tab.vm.showOotContentFilter)
        tag: "OOT"
        tagTint: theme.gold
        tagText: theme.goldBright
        tint: theme.accent
        labels: tab.vm ? tab.vm.ootContentLabels : "Any contents"
        bits: tab.vm ? tab.vm.ootContentBits : "0"
        selected: tab.vm ? tab.vm.ootContentFilterMask : 0
        onPicked: mask => tab.vm.ootContentFilterMask = mask
    }

    ContentFilter {
        visible: tab.tracking && !!(tab.vm && tab.vm.showMmContentFilter)
        tag: "MM"
        tagTint: theme.mm
        tagText: theme.mmBright
        tint: theme.mm
        labels: tab.vm ? tab.vm.mmContentLabels : "Any contents"
        bits: tab.vm ? tab.vm.mmContentBits : "0"
        selected: tab.vm ? tab.vm.mmContentFilterMask : 0
        onPicked: mask => tab.vm.mmContentFilterMask = mask
    }

    ContentFilter {
        visible: tab.tracking && !!(tab.vm && tab.vm.showGossipFilter)
        tag: "HINTS"
        tagTint: theme.hint
        tagText: theme.hintBright
        tint: theme.hint
        bright: theme.hintBright
        ink: theme.hintInk
        summaryText: tab.vm ? tab.vm.gossipSummary : ""
        labels: tab.vm ? tab.vm.gossipLabels : "Any check"
        bits: tab.vm ? tab.vm.gossipBits : "0"
        selected: tab.vm ? tab.vm.gossipFilterMask : 0
        onPicked: mask => tab.vm.gossipFilterMask = mask
        onCommanded: tab.vm.openGossipList()
    }

    GoldCheck {
        visible: tab.tracking && !!(tab.vm && tab.vm.showHideMarked)
        text: tab.vm ? tab.vm.hideMarkedText : ""
        wrap: false
        on: tab.vm ? tab.vm.hideMarkedFoolish : false
        onFlipped: value => tab.vm.hideMarkedFoolish = value
    }

    GoldCheck {
        visible: !!(tab.vm && tab.vm.devMode)
        text: "Force-unlock mode"
        tint: theme.error
        on: tab.vm ? tab.vm.forceUnlockMode : false
        ToolTip.visible: hovered
        ToolTip.delay: 500
        ToolTip.text: "Cheat: click an open check to arm it, then click again to force-complete it. The running game grants its item through the normal pipeline."
        onFlipped: value => tab.vm.forceUnlockMode = value
    }

    Text {
        Layout.fillWidth: true
        visible: !!(tab.vm && tab.vm.forceUnlockMode)
        wrapMode: Text.WordWrap
        text: "Cheat active: click an open check, then click again to confirm."
        color: theme.error
        font.family: theme.font
        font.pixelSize: 12
    }

    Rectangle {
        Layout.fillWidth: true
        visible: tab.tracking
        height: 1
        color: theme.alpha(theme.accent, 0.2)
    }

    RowLayout {
        Layout.fillWidth: true
        visible: !!(tab.vm && tab.vm.hiddenMatches > 0)
        spacing: 6

        Text {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: tab.vm ? tab.vm.hiddenMatchesText : ""
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }

        LinkButton {
            text: "Show them"
            font.pixelSize: 12
            onClicked: tab.vm.showAllMatches()
        }
    }

    Text {
        Layout.fillWidth: true
        visible: tab.tracking && list.count === 0
        wrapMode: Text.WordWrap
        text: tab.vm ? tab.vm.emptyListText : ""
        textFormat: Text.PlainText
        color: theme.faint
        font.family: theme.font
        font.pixelSize: 12
    }

    readonly property var rows: tab.vm ? tab.vm.visibleChecks : []
    onRowsChanged: list.reload()

    ListView {
        id: list
        Layout.fillWidth: true
        Layout.fillHeight: true
        clip: true
        ScrollBar.vertical: ScrollBar { }

        property int seenResetToken: -1
        property bool reloading: false
        property string flashTarget: ""
        property string topKey: ""
        property int topIndex: 0
        property real topOffset: 0

        onContentYChanged: {
            if (reloading || count === 0) {
                return
            }
            const index = indexAt(0, contentY + 1)
            const item = index >= 0 ? itemAtIndex(index) : null
            if (item) {
                topIndex = index
                topOffset = contentY - item.y
                topKey = tab.vm.keyAt(index)
            }
        }

        function reload() {
            const token = tab.vm ? tab.vm.scrollResetToken : 0
            const keep = token === seenResetToken && topKey.length > 0
            seenResetToken = token
            reloading = true
            model = tab.rows
            if (keep && count > 0) {
                const found = tab.vm.indexOfKey(topKey)
                positionViewAtIndex(Math.min(found >= 0 ? found : topIndex, count - 1), ListView.Beginning)
                if (found >= 0) {
                    contentY += topOffset
                }
                returnToBounds()
            } else {
                topKey = ""
            }
            reloading = false
        }

        Component.onCompleted: reload()

        function flash(key) {
            const found = tab.vm.indexOfKey(key)
            if (found >= 0) {
                positionViewAtIndex(found, ListView.Center)
            }
            flashTarget = key
            flashEnd.restart()
        }

        Timer {
            id: flashEnd
            interval: 1700
            onTriggered: list.flashTarget = ""
        }

        delegate: Item {
            id: row
            required property int index
            readonly property var check: tab.vm.checkAt(index)
            readonly property bool foolish: row.check.foolishTag.length > 0
            readonly property bool flashing: list.flashTarget.length > 0 && list.flashTarget === row.check.gameTag + ":" + row.check.checkId
            onFlashingChanged: if (flashing) flashFade.restart()
            Component.onCompleted: if (flashing) flashFade.restart()
            readonly property bool clickable: !!(tab.vm && tab.vm.forceUnlockMode) && !row.check.collected && !row.check.isPending && row.check.checkId.length > 0
            readonly property color nameColor: row.check.isArmed ? theme.error
                                             : row.check.isPending ? theme.warning
                                             : row.check.collected ? theme.success
                                             : row.check.inLogic ? theme.text : theme.faint
            width: list.width - 10
            height: body.implicitHeight + 12

            Rectangle {
                anchors.fill: parent
                color: row.check.isArmed ? theme.alpha(theme.error, 0.15)
                     : hover.hovered && row.clickable ? theme.alpha(theme.accent, 0.08) : "transparent"
            }

            Rectangle {
                id: flashFill
                anchors.fill: parent
                color: theme.alpha(theme.accent, 0.3)
                opacity: 0

                SequentialAnimation {
                    id: flashFade
                    PropertyAction { target: flashFill; property: "opacity"; value: 1 }
                    PauseAnimation { duration: 640 }
                    NumberAnimation { target: flashFill; property: "opacity"; to: 0; duration: 960; easing.type: Easing.OutCubic }
                }
            }

            Rectangle {
                anchors.bottom: parent.bottom
                width: parent.width
                height: 1
                color: theme.alpha(theme.accent, 0.1)
            }

            RowLayout {
                id: body
                anchors.left: parent.left
                anchors.right: parent.right
                anchors.verticalCenter: parent.verticalCenter
                spacing: 6

                Rectangle {
                    Layout.alignment: Qt.AlignTop
                    Layout.topMargin: 1
                    implicitWidth: tag.implicitWidth + 10
                    implicitHeight: tag.implicitHeight + 2
                    radius: 4
                    color: theme.alpha(row.check.gameTag === "MM" ? theme.mm : theme.gold, 0.16)

                    Text {
                        id: tag
                        anchors.centerIn: parent
                        text: row.check.gameTag
                        color: row.check.gameTag === "MM" ? theme.mmBright : theme.goldBright
                        font.family: theme.font
                        font.pixelSize: 10
                    }
                }

                ColumnLayout {
                    Layout.fillWidth: true
                    spacing: 1

                    Text {
                        Layout.fillWidth: true
                        wrapMode: Text.WordWrap
                        textFormat: Text.PlainText
                        text: row.check.displayName
                        color: row.nameColor
                        opacity: row.foolish ? 0.7 : 1
                        font.family: theme.font
                        font.pixelSize: 13
                    }

                    Text {
                        Layout.fillWidth: true
                        visible: row.check.collected && text.length > 0
                        wrapMode: Text.WordWrap
                        textFormat: Text.PlainText
                        text: row.check.itemText
                        color: theme.dim
                        font.family: theme.font
                        font.pixelSize: 12
                    }

                    Flow {
                        Layout.fillWidth: true
                        Layout.topMargin: 1
                        visible: marks.count > 0 || itemHint.visible || foolishMark.visible
                        spacing: 4

                        Repeater {
                            id: marks
                            model: row.check.pathTag.length > 0 ? row.check.pathTag.split("|") : []

                            delegate: Mark {
                                required property var modelData
                                text: modelData
                                ink: theme.success
                                fill: true
                            }
                        }

                        Mark {
                            id: itemHint
                            visible: row.check.itemHint.length > 0
                            text: row.check.itemHint
                            ink: theme.warning
                            fill: true
                        }

                        Mark {
                            id: foolishMark
                            visible: row.foolish
                            text: row.check.foolishTag
                            ink: theme.faint
                        }
                    }
                }

                AbstractButton {
                    id: hintButton
                    Layout.alignment: Qt.AlignTop
                    implicitWidth: 17
                    implicitHeight: 17
                    visible: !!(tab.vm && tab.vm.showHints) && row.check.hasHint && !row.check.collected
                    hoverEnabled: true
                    Accessible.name: "Show what this check requires"
                    ToolTip.visible: hovered
                    ToolTip.delay: 500
                    ToolTip.text: "Show what this check requires"
                    onClicked: tab.vm.showHint(row.index)

                    background: Rectangle {
                        radius: width / 2
                        color: theme.alpha(theme.accent, hintButton.hovered ? 0.4 : 0.2)
                        border.width: 1
                        border.color: hintButton.hovered ? theme.accentBright : theme.alpha(theme.accent, 0.7)
                    }

                    contentItem: Text {
                        text: "?"
                        horizontalAlignment: Text.AlignHCenter
                        verticalAlignment: Text.AlignVCenter
                        color: hintButton.hovered ? theme.accentBright : theme.accent
                        font.family: theme.font
                        font.pixelSize: 11
                        font.weight: Font.DemiBold
                    }
                }
            }

            HoverHandler {
                id: hover
                cursorShape: row.clickable ? Qt.PointingHandCursor : Qt.ArrowCursor
            }

            TapHandler {
                enabled: row.clickable || row.check.isArmed
                onTapped: tab.vm.clickVisible(row.index)
            }

            TapHandler {
                acceptedButtons: Qt.RightButton
                enabled: row.check.checkId.length > 0
                onTapped: eventPoint => rowMenu.show(row, eventPoint.position)
            }
        }
    }

    component Mark: Rectangle {
        property alias text: label.text
        property color ink
        property bool fill: false

        implicitWidth: label.implicitWidth + 10
        implicitHeight: 16
        radius: 3
        color: fill ? theme.alpha(ink, 0.08) : "transparent"
        border.width: 1
        border.color: fill ? theme.alpha(ink, 0.5) : theme.alpha(ink, 0.6)

        Text {
            id: label
            anchors.centerIn: parent
            textFormat: Text.PlainText
            color: parent.ink
            font.family: theme.font
            font.pixelSize: 11
        }
    }

    component MenuNote: GoldMenuItem {
        enabled: false
        implicitHeight: visible ? 22 : 0
        font.pixelSize: 12
    }

    Menu {
        id: rowMenu

        property string rowKey: ""
        property var check: null

        function show(row, point) {
            rowKey = tab.vm.keyAt(row.index)
            check = row.check
            popup(row, point.x, point.y)
        }

        padding: 4

        background: Rectangle {
            implicitWidth: 220
            color: theme.field
            radius: 4
            border.width: 1
            border.color: theme.accent
        }

        GoldMenuItem {
            visible: !!rowMenu.check && !rowMenu.check.collected
            implicitHeight: visible ? 28 : 0
            text: rowMenu.check && rowMenu.check.markedFoolish ? "Unmark foolish" : "Mark as foolish"
            onTriggered: tab.vm.toggleFoolish(rowMenu.rowKey)
        }

        MenuNote {
            visible: !!rowMenu.check && !rowMenu.check.collected && rowMenu.check.hintFoolish && !rowMenu.check.markedFoolish
            text: "Already foolish from a gossip hint."
        }

        GoldMenuItem {
            visible: !!rowMenu.check && !rowMenu.check.collected && rowMenu.check.hasHint && !!(tab.vm && tab.vm.showHints)
            implicitHeight: visible ? 28 : 0
            text: "Show what it requires"
            onTriggered: tab.vm.showHint(tab.vm.indexOfKey(rowMenu.rowKey))
        }

        MenuNote {
            visible: !!rowMenu.check && rowMenu.check.collected
            text: "Collected checks cannot be marked."
        }
    }

    readonly property string flashKey: tab.vm ? tab.vm.flashKey : ""
    onFlashKeyChanged: {
        if (flashKey.length > 0) {
            const key = flashKey
            tab.vm.clearFlash()
            Qt.callLater(() => list.flash(key))
        }
    }

    readonly property string gossipNotice: tab.vm ? tab.vm.gossipNotice : ""
    onGossipNoticeChanged: {
        if (gossipNotice.length > 0) {
            toast.text = gossipNotice
            toast.open()
            toastEnd.restart()
            tab.vm.clearGossipNotice()
        }
    }

    Timer {
        id: toastEnd
        interval: 2800
        onTriggered: toast.close()
    }

    Popup {
        id: toast

        property string text

        x: 0
        y: tab.height - height
        width: tab.width
        padding: 8
        modal: false
        focus: false
        closePolicy: Popup.NoAutoClose

        background: Rectangle {
            color: theme.raised
            radius: 6
            border.width: 1
            border.color: theme.accent
        }

        contentItem: Text {
            wrapMode: Text.WordWrap
            text: toast.text
            textFormat: Text.PlainText
            color: theme.text
            font.family: theme.font
            font.pixelSize: 12
        }
    }

    readonly property bool gossipListOpen: !!(tab.vm && tab.vm.gossipListOpen)
    onGossipListOpenChanged: gossipListOpen ? gossipPopup.open() : gossipPopup.close()

    PanelPopup {
        id: gossipPopup
        anchors.centerIn: parent
        width: tab.width
        height: Math.min(implicitHeight, tab.height)
        title: "Gossip hints"
        onClosed: if (tab.vm) tab.vm.closeGossipList()

        Text {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "Hints you have read at gossip stones. Click a place to show only its checks."
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }

        ListView {
            id: gossipList
            Layout.fillWidth: true
            Layout.preferredHeight: Math.min(contentHeight, 440)
            clip: true
            model: tab.vm ? tab.vm.gossipRows : []
            ScrollBar.vertical: ScrollBar { }

            delegate: ColumnLayout {
                id: entry
                required property int index
                readonly property var hint: tab.vm.gossipRowAt(index)
                width: gossipList.width - 12
                spacing: 2

                Text {
                    Layout.fillWidth: true
                    Layout.topMargin: 4
                    visible: entry.hint.heading.length > 0
                    text: entry.hint.heading
                    color: theme.accentBright
                    font.family: theme.font
                    font.pixelSize: 13
                    font.weight: Font.DemiBold
                }

                Text {
                    Layout.fillWidth: true
                    Layout.topMargin: 6
                    visible: entry.hint.heading.length === 0
                    wrapMode: Text.WordWrap
                    text: entry.hint.sentence
                    textFormat: Text.RichText
                    color: entry.hint.other ? theme.dim : theme.text
                    linkColor: theme.accent
                    lineHeight: 1.1
                    font.family: theme.font
                    font.pixelSize: 13
                    onLinkActivated: tab.vm.showGossipRegion(entry.index)

                    HoverHandler {
                        cursorShape: parent.hoveredLink.length > 0 ? Qt.PointingHandCursor : Qt.ArrowCursor
                    }
                }

                RowLayout {
                    Layout.fillWidth: true
                    Layout.bottomMargin: 6
                    visible: entry.hint.heading.length === 0
                    spacing: 8

                    Text {
                        Layout.fillWidth: true
                        wrapMode: Text.WordWrap
                        text: entry.hint.stones
                        textFormat: Text.PlainText
                        color: theme.faint
                        font.family: theme.font
                        font.pixelSize: 11
                    }

                    LinkButton {
                        visible: entry.hint.canShowCheck
                        text: "Show check"
                        font.pixelSize: 11
                        onClicked: tab.vm.showGossipCheck(entry.index)
                    }
                }

                Rectangle {
                    Layout.fillWidth: true
                    visible: entry.hint.heading.length === 0
                    height: 1
                    color: theme.alpha(theme.accent, 0.1)
                }
            }
        }

        Text {
            Layout.fillWidth: true
            visible: text.length > 0
            text: tab.vm ? tab.vm.gossipJunkText : ""
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }
    }

    readonly property bool hintOpen: !!(tab.vm && tab.vm.hintOpen)
    onHintOpenChanged: hintOpen ? hintPopup.open() : hintPopup.close()
    Component.onCompleted: if (hintOpen) hintPopup.open()

    PanelPopup {
        id: hintPopup
        anchors.centerIn: parent
        width: tab.width
        height: Math.min(implicitHeight, tab.height)
        title: tab.vm ? tab.vm.hintTitle : ""
        onClosed: if (tab.vm) tab.vm.closeHint()

        Text {
            Layout.fillWidth: true
            wrapMode: Text.WordWrap
            text: "What the check itself requires. Getting to it is not included."
            color: theme.dim
            font.family: theme.font
            font.pixelSize: 12
        }

        ListView {
            id: hintList
            Layout.fillWidth: true
            Layout.preferredHeight: Math.min(contentHeight, 440)
            clip: true
            model: tab.vm ? tab.vm.hintLines : []
            ScrollBar.vertical: ScrollBar { }

            delegate: RowLayout {
                id: line
                required property int index
                readonly property var hint: tab.vm.hintLineAt(index)
                width: hintList.width - 12
                spacing: 6

                Item {
                    implicitWidth: line.hint.depth * 14
                }

                Text {
                    visible: line.hint.bullet
                    text: "\u2022"
                    color: theme.faint
                    font.family: theme.font
                    font.pixelSize: 13
                }

                Text {
                    Layout.fillWidth: true
                    wrapMode: Text.WordWrap
                    text: line.hint.heading ? line.hint.text
                          : line.hint.rich(theme.success.toString(), theme.faint.toString(), theme.text.toString())
                    textFormat: line.hint.heading ? Text.PlainText : Text.RichText
                    color: line.hint.heading ? theme.accentBright : theme.text
                    font.family: theme.font
                    font.pixelSize: 13
                    font.weight: line.hint.heading ? Font.DemiBold : Font.Normal
                }
            }
        }
    }
}

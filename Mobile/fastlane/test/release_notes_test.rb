# Run from Mobile/: ruby fastlane/test/release_notes_test.rb
require "minitest/autorun"
require_relative "../release_notes"

class ReleaseNotesTest < Minitest::Test
  GENERATED = <<~MD
    ## What's Changed
    * docs: add Google Play badge to README by @ricardotill in https://github.com/o/r/pull/155
    * feat: audit log for money and admin actions by @ricardotill in https://github.com/o/r/pull/157
    * feat(mobile): list animations and store assets by @ricardotill in https://github.com/o/r/pull/165
    * fix!: ask for push permission at start by @ricardotill in https://github.com/o/r/pull/154
    * Bump the nuget-minor-patch group with 1 update by @dependabot[bot] in https://github.com/o/r/pull/162
    * chore(deps-dev): bump the npm group in /Frontend by @dependabot[bot] in https://github.com/o/r/pull/161

    ## New Contributors
    * @someone made their first contribution in https://github.com/o/r/pull/1

    **Full Changelog**: https://github.com/o/r/compare/v3.17.1...v3.18.0
  MD

  def test_generated_notes_become_user_facing_bullets
    expected = <<~TEXT.chomp
      • Audit log for money and admin actions
      • List animations and store assets
      • Ask for push permission at start
    TEXT
    assert_equal expected, ReleaseNotes.to_store_text(GENERATED, limit: 500)
  end

  def test_repeated_section_is_listed_once
    assert_equal ReleaseNotes.to_store_text(GENERATED, limit: 500),
                 ReleaseNotes.to_store_text("#{GENERATED}\n#{GENERATED}", limit: 500)
  end

  def test_hand_written_notes_keep_their_text_without_markdown
    markdown = "## Nieuw\n- **Kaarten** bij [evenementen](https://example.nl)\n- `Vingeren` met *teams*\n\nVeel plezier!"
    assert_equal "Nieuw\n• Kaarten bij evenementen\n• Vingeren met teams\n\nVeel plezier!",
                 ReleaseNotes.to_store_text(markdown, limit: 500)
  end

  def test_only_internal_changes_are_still_listed
    markdown = "* ci: faster builds by @a in https://g/1\n* chore: tidy up by @a in https://g/2"
    assert_equal "• Faster builds\n• Tidy up", ReleaseNotes.to_store_text(markdown, limit: 500)
  end

  def test_empty_notes_give_nil
    assert_nil ReleaseNotes.to_store_text(nil, limit: 500)
    assert_nil ReleaseNotes.to_store_text("**Full Changelog**: https://g/compare/a...b", limit: 500)
  end

  def test_long_notes_are_cut_at_a_line_boundary
    markdown = (1..100).map { |i| "* feat: change number #{i}" }.join("\n")
    text = ReleaseNotes.to_store_text(markdown, limit: 500)
    assert_operator text.length, :<=, 500
    assert text.end_with?("\n…")
    assert text.lines[-2].match?(/\A• Change number \d+\n\z/)
  end

  def test_one_long_line_is_cut_inside_the_line
    text = ReleaseNotes.to_store_text("a" * 600, limit: 500)
    assert_equal 500, text.length
    assert text.end_with?("…")
  end

  def test_fetch_without_repo_or_tag_gives_nil
    assert_nil ReleaseNotes.fetch(repo: "", tag: "v1.0.0")
    assert_nil ReleaseNotes.fetch(repo: "o/r", tag: nil)
  end
end

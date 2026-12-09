require "json"
require "net/http"
require "uri"

# The stores' "What's new" text: the GitHub Release notes of the tag being shipped, as plain text.
#
# GitHub's generated notes ("## What's Changed", "* feat(mobile): x by @user in https://.../pull/1",
# "**Full Changelog**: ...") become one "• X" line per user-facing change: headings, links, authors, PR URLs,
# Dependabot bumps and chore/ci/docs/test/... entries go, so do duplicate lines. Hand-written notes keep their text,
# minus the Markdown. The text is cut at a line boundary to the store's limit.
module ReleaseNotes
  # Store limits in characters.
  PLAY_LIMIT = 500         # Google Play release notes, per language
  APP_STORE_LIMIT = 4000   # App Store "What's New" and TestFlight "What to Test"

  # Conventional Commit types that never mean anything to app users.
  INTERNAL_TYPES = %w[build chore ci docs refactor style test revert].freeze
  # Sections of GitHub's generated notes that list people, not changes.
  SKIPPED_SECTIONS = /\A(new contributors|contributors)\z/i
  BULLET = "• ".freeze

  module_function

  # The release notes for `tag` from the GitHub API, or nil when the release doesn't exist (yet), is a draft the
  # token can't see, or the API fails: callers fall back to the tag message.
  def fetch(repo:, tag:, token: nil, api_url: "https://api.github.com")
    return nil if repo.to_s.empty? || tag.to_s.empty?

    uri = URI("#{api_url}/repos/#{repo}/releases/tags/#{URI.encode_www_form_component(tag)}")
    request = Net::HTTP::Get.new(uri)
    request["Accept"] = "application/vnd.github+json"
    request["X-GitHub-Api-Version"] = "2022-11-28"
    request["Authorization"] = "Bearer #{token}" unless token.to_s.empty?
    response = Net::HTTP.start(uri.host, uri.port, use_ssl: uri.scheme == "https", open_timeout: 10, read_timeout: 20) do |http|
      http.request(request)
    end
    return nil unless response.is_a?(Net::HTTPSuccess)

    JSON.parse(response.body)["body"]
  rescue StandardError
    nil
  end

  # Markdown release notes → plain store text of at most `limit` characters (nil when nothing is left).
  def to_store_text(markdown, limit:)
    lines = plain_lines(markdown.to_s)
    # Only internal changes (a CI-only release): list them rather than leave the field empty.
    lines = plain_lines(markdown.to_s, keep_internal: true) if lines.empty?
    text = truncate(lines, limit)
    text.empty? ? nil : text
  end

  def plain_lines(markdown, keep_internal: false)
    lines = []
    skipping = false
    markdown.gsub(/<!--.*?-->/m, "").gsub("\r\n", "\n").each_line do |raw|
      line = raw.rstrip

      if (heading = line[/\A\s*\#{1,6}\s+(.*)\z/, 1])
        heading = inline(heading)
        skipping = heading.match?(SKIPPED_SECTIONS)
        # GitHub's own "What's Changed" heading says nothing; keep the headings someone wrote.
        lines << heading unless skipping || heading.match?(/\Awhat['’]?s changed\z/i) || heading.empty?
        next
      end
      next if skipping && !line.strip.empty?
      next if line.match?(/\A\s*\*\*Full Changelog\*\*/i)

      if (item = line[/\A\s*[-*+]\s+(.*)\z/, 1] || line[/\A\s*\d+[.)]\s+(.*)\z/, 1])
        next if item.match?(/\sby @dependabot(\[bot\])?\b/i) || item.match?(/\A(chore\(deps|bump )/i)

        item = item.sub(/\s+by\s+@[\w\-\[\]]+(\s+in\s+\S+)?\s*\z/, "")
        type = item[/\A(\w+)(\([^)]*\))?!?:\s+/, 1]
        next if type && !keep_internal && INTERNAL_TYPES.include?(type.downcase)

        item = inline(item.sub(/\A\w+(\([^)]*\))?!?:\s+/, ""))
        next if item.empty?

        lines << "#{BULLET}#{item[0].upcase}#{item[1..]}"
      else
        lines << inline(line)
      end
    end

    # One copy of each line; blank lines only between paragraphs (not inside a list, at the ends or twice in a row).
    seen = {}
    lines = lines.select { |l| l.empty? || !seen.key?(l) && (seen[l] = true) }
    lines = lines.chunk_while { |a, b| a.empty? && b.empty? }.map(&:first)
    lines = lines.each_with_index.reject do |l, i|
      l.empty? && lines[i - 1]&.start_with?(BULLET) && lines[i + 1]&.start_with?(BULLET)
    end.map(&:first)
    lines.shift while lines.first&.empty?
    lines.pop while lines.last&.empty?
    lines
  end

  # Inline Markdown → text: links and images keep their text, bare URLs, emphasis and code marks go.
  def inline(text)
    text
      .gsub(/!\[([^\]]*)\]\([^)]*\)/, '\1')
      .gsub(/\[([^\]]+)\]\([^)]*\)/, '\1')
      .gsub(%r{<?https?://\S+>?}, "")
      .gsub(/<\/?[a-z][^>]*>/i, "")
      .gsub(/(\*\*|__)(.+?)\1/, '\2')
      .gsub(/(?<![\w*])\*(?!\s)(.+?)(?<!\s)\*(?![\w*])/, '\1')
      .gsub(/(?<![\w_])_(?!\s)(.+?)(?<!\s)_(?![\w_])/, '\1')
      .gsub(/`+([^`]*)`+/, '\1')
      .gsub(/\A\s*>\s?/, "")
      .gsub(/[ \t]+/, " ")
      .strip
  end

  # Whole lines up to `limit` characters; a cut adds "…" so readers know there was more.
  def truncate(lines, limit)
    text = lines.join("\n")
    return text if text.length <= limit

    ellipsis = "\n…"
    kept = []
    lines.each do |line|
      candidate = (kept + [line]).join("\n")
      break if candidate.length + ellipsis.length > limit

      kept << line
    end
    kept.pop while kept.last&.empty?
    # A single line longer than the limit: cut it inside the line.
    return "#{text[0, limit - 1].rstrip}…" if kept.empty?

    kept.join("\n") + ellipsis
  end
end

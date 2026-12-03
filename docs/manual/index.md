---
title: Model boat manual
description: Find your way from first connection to running your model on the water.
permalink: /manual/
---

Setting up a new model? Start with [Understanding Vektor]({{ '/manual/understanding-vektor/' | relative_url }}) and then continue at the workbench. For an existing boat, choose the job you have in front of you.

If you already have Vektor open, find the screen you’re using in the [app guide]({{ '/app/' | relative_url }}).

{% for section in site.data.manual %}
## {{ section.title }}

{{ section.description }}

{% for chapter in section.chapters %}- [{{ chapter.title }}]({{ chapter.url | relative_url }})
{% endfor %}
{% endfor %}
